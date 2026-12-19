using System.Text.Json;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// <c>Proof.MakeProfile</c> on a machine that cannot do it: it says so before anything is fetched, with the word of what it
/// lacks and the figures in its own log alone; and on a machine without a git the portable one is fetched where one is
/// pinned. The small toolchain of the tests stands for the revision's release; Lean itself does not run.
/// </summary>
[TestFixture]
public sealed class ProofProfileMakeTaskTests
{
    #region Constants

    private const string VERSION = "4.35.0";

    #endregion

    #region Refusal Tests

    [Test]
    public async Task AMachineWithoutAGitIsToldSoAtOnceWhereNoneIsPinnedTest()
    {
        using var rig = new ProofNodeRig();
        rig.Programs = () => new ProofProfilePrograms { Curl = "curl" };

        var made = await MakeAsync(rig);

        Assert.That((made.FaultCode, made.FaultMessage), Is.EqualTo((ProofResultWords.PROFILE_UNAVAILABLE, ProofNodeFaults.NO_GIT)));
        Assert.That(rig.Server.Requests, Is.Empty, "not even the release's description");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task AMachineWithoutACurlIsToldSoAtOnceTest(bool portableGit)
    {
        using var rig = new ProofNodeRig(portableGit: portableGit);
        rig.Programs = () => new ProofProfilePrograms { Git = portableGit ? null : "git" };

        var made = await MakeAsync(rig);

        Assert.That((made.FaultCode, made.FaultMessage), Is.EqualTo((ProofResultWords.PROFILE_UNAVAILABLE, ProofNodeFaults.NO_CURL)));
        Assert.That(rig.Server.Requests, Is.Empty);
    }

    [Test]
    public async Task TooLittleDiskForTheWholeWorkIsToldBeforeTheReleaseIsFetchedTest()
    {
        // Enough for the toolchain, and not for what follows it.
        using var rig = new ProofNodeRig();
        rig.Free = ProofProfileMathlib.DISK;

        var made = await MakeAsync(rig);

        Assert.Multiple(() =>
        {
            Assert.That((made.FaultCode, made.FaultMessage), Is.EqualTo((ProofResultWords.DISK_INSUFFICIENT, ProofNodeFaults.DISK)));
            Assert.That(rig.Server.Requests, Is.EqualTo(new[] { "/" + ProofNodeRig.RELEASE }), "the release's description, which says how large it is");
            Assert.That(rig.Log.Text, Does.Contain($"the store's volume has {rig.Free} bytes free").And.Contain($"{ProofProfileMathlib.DISK} for the programs' own folder"), "the figures are the machine's own");
        });
    }

    [Test]
    public async Task ADiskThatFillsWhileTheJobsFilesAreWrittenIsTheDisksFaultTest()
    {
        using var rig = new ProofNodeRig();
        rig.Programs = () => throw new IOException(rig.Root + " cannot be written", OperatingSystem.IsWindows() ? unchecked((int)0x80070070) : 28);

        var made = await MakeAsync(rig);

        Assert.That((made.FaultCode, made.FaultMessage), Is.EqualTo((ProofResultWords.DISK_INSUFFICIENT, ProofNodeFaults.DISK)));
        Assert.That(rig.Log.Text, Does.Contain("the disk is full").And.Not.Contain(rig.Root));
    }

    #endregion

    #region Portable Git Tests

    [Test]
    public async Task AMachineWithoutAGitTakesThePortableOneTest()
    {
        using var rig = new ProofNodeRig(portableGit: true);
        rig.Programs = () => new ProofProfilePrograms { Curl = "curl" };

        var made = await MakeAsync(rig);

        Assert.Multiple(() =>
        {
            Assert.That(rig.Server.Requests, Is.EqualTo(new[] { "/" + ProofNodeRig.RELEASE, "/git", "/toolchain-1" }));
            Assert.That(made.Steps.Select(step => $"{step.Part} {step.Stage}").Take(3), Is.EqualTo(new[] { "git fetch", "git unpack", "git verify" }));
            Assert.That(rig.Log.Text, Does.Contain("the pinned portable git"));
            Assert.That((made.FaultCode, made.FaultMessage), Is.EqualTo((ProofResultWords.PROFILE_UNAVAILABLE, "the release is not the Lean build the manifest names")), "and Lean is what it meets next");
        });
    }

    [Test]
    public async Task AMachinesOwnGitIsUsedFirstTest()
    {
        using var rig = new ProofNodeRig(portableGit: true);

        await MakeAsync(rig);

        Assert.That(rig.Server.Requests, Has.None.EqualTo("/git"));
        Assert.That(rig.Log.Text, Does.Contain("the machine's own git"));
    }

    [Test]
    public async Task AGitThatCannotBeHadIsToldInItsOwnWordsTest()
    {
        using var rig = new ProofNodeRig(portableGit: true);
        rig.Programs = () => new ProofProfilePrograms { Curl = "curl" };
        rig.Server.Serve("git", new ProofProfileServerFile([1]) { Head = (_, _) => "HTTP/1.1 404 Not Found\nContent-Length: 0" });

        var made = await MakeAsync(rig);

        Assert.That((made.FaultCode, made.FaultMessage), Is.EqualTo((ProofResultWords.PROFILE_UNAVAILABLE, ProofNodeFaults.GIT)));
        Assert.That(rig.Server.Requests, Has.None.Contains("toolchain"));
    }

    #endregion

    #region Install Tests

    [TestCase(false)]
    [TestCase(true)]
    public async Task TheDiskIsAskedForAgainOnceTheFilesAreHereTest(bool enough)
    {
        using var rig = new ProofNodeRig();
        var packed = rig.In("1234.ltar");
        await File.WriteAllBytesAsync(packed, JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, byte[]> { [".lake/build/lib/lean/Mathlib.olean"] = [1, 2, 3] }));
        var ltar = new ProofProfileLtarData { Key = "1234", Sha256 = ProofPackageCodec.HashFile(packed), Bytes = new FileInfo(packed).Length };
        using var held = await rig.Node.PrepareAsync(ProofProfileUse.Confirm, null, rig.Logger, CancellationToken.None);
        rig.Free = enough ? 2 * ProofProfileNeed.MARGIN : ProofProfileNeed.MARGIN;

        async Task<ProofProfileList> InstallAsync()
        {
            return await ProofProfileInstall.RunAsync(rig.Node, new ProofLeanSetup { Root = held.Setup!.Root }, Replay(rig), [packed], [ltar], [], CancellationToken.None);
        }

        if (enough)
        {
            Assert.That((await InstallAsync()).Entries, Has.Count.EqualTo(1));
            return;
        }

        var failure = Assert.ThrowsAsync<ProofProfileException>(InstallAsync);
        Assert.Multiple(() =>
        {
            Assert.That(failure!.Fault, Is.EqualTo(ProofProfileFault.Disk));
            Assert.That(failure.Message, Does.Contain($"has {ProofProfileNeed.MARGIN} bytes free"));
            Assert.That(rig.Tools.Unpacks, Is.Zero);
            Assert.That(Directory.GetFileSystemEntries(Path.Combine(rig.Node.Store.Folder, "staging")), Is.Empty);
        });
    }

    #endregion

    #region Tools

    private static async Task<ProofProfileMadeData> MakeAsync(ProofNodeRig rig)
    {
        rig.Server.Serve(ProofNodeRig.RELEASE, new ProofProfileServerFile(Description(rig.Node.Set!.Toolchain.Archive)));
        var folder = rig.In("job");
        Directory.CreateDirectory(folder);
        var request = new ProofProfileRequestData
        {
            Ticket = ProofTickets.New(), RequiredControllerVersion = ControllerBuildInfo.VERSION, Lean = VERSION, LeanGithash = new string('a', 40), Mathlib = new string('b', 40)
        };
        var made = await new ProofProfileMakeTask(rig.Node, rig.Blobs, rig.Logger, rig.Node.Releases).RunAsync(request, folder, null, CancellationToken.None);
        ProofNodeLeaks.AssertNone(rig.Root, [made.FaultMessage]);
        Assert.That(made.FaultMessage, Does.Not.Match("[0-9]{4}"), "no figure of the machine");
        return made;
    }

    /// <summary>GitHub's description of a release whose archive, on every platform, is the tests' small toolchain.</summary>
    private static byte[] Description(ProofProfileArchive archive)
    {
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            assets = new[] { "windows", "linux", "darwin_aarch64" }.Select(platform => new
            {
                name = $"lean-{VERSION}-{platform}.tar.zst", size = archive.Bytes, digest = "sha256:" + archive.Sha256,
                browser_download_url = $"{ProofProfileReleases.DOWNLOADS}{VERSION}/lean-{VERSION}-{platform}.tar.zst"
            })
        });
    }

    private static ProofProfileReplay Replay(ProofNodeRig rig)
    {
        return ProofProfileReplay.Release(VERSION, new string('a', 40), new string('b', 40), rig.Node.Set!.Toolchain.Archive);
    }

    #endregion
}
