using System.Text;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The preparation of the making of a replay profile: the revision's toolchain, and the portable git where the machine
/// has none, fetched first, held to its pins and kept; and the disk of the whole work asked for before any of it.
/// </summary>
[TestFixture]
public sealed class ProofProfilePreparationMakeTests : ProofProfilePreparationTestBase
{
    #region Fields

    private static readonly ProofProfileGitSample GIT = new();

    #endregion

    #region Git Tests

    [Test]
    public async Task AMachineWithoutAGitGetsThePortableOneFirstAndKeepsItTest()
    {
        var progress = new ProofProfileProgressLog();

        using var answer = await Preparation(Set()).RunAsync(progress, CancellationToken.None, ProofProfileUse.Make);

        Assert.That(answer.Reason, Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(answer.Git!), Is.EqualTo(ProofProfileGitSample.PROGRAM));
            Assert.That(answer.Git, Does.StartWith(m_folder.In("store", "parts", "git-")));
            Assert.That(File.Exists(Path.Combine(answer.Setup!.Bin, "lake")), Is.True);
            Assert.That(m_server.Requests, Is.EqualTo(new[] { "/git", $"/toolchain-{SAMPLE.Version}" }), "the small one first");
            Assert.That(progress.Steps, Is.EqualTo(new[] { "Toolchain Look", "Git Fetch", "Git Unpack", "Git Verify", "Toolchain Fetch", "Toolchain Unpack", "Toolchain Verify" }));
            Assert.That(progress.PlannedBytes, Is.EqualTo(GIT.Archive.Length + SAMPLE.ToolchainArchive.Length), "what is put into the store later is no part of this fetch");
            Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "fetch")), Is.Empty);
        });

        // A second making fetches nothing, and neither does one after another use has swept the store.
        using (var check = await Preparation(Set()).RunAsync(null, CancellationToken.None))
            Assert.That(check.Reason, Is.Empty);

        var requests = m_server.Requests.Count;
        using var again = await Preparation(Set()).RunAsync(null, CancellationToken.None, ProofProfileUse.Make);
        Assert.That((again.Git, m_server.Requests.Count), Is.EqualTo((answer.Git, requests)));
    }

    [Test]
    public async Task AMachineWithAGitFetchesNoneTest()
    {
        using var answer = await Preparation(Set(needsGit: false)).RunAsync(null, CancellationToken.None, ProofProfileUse.Make);

        Assert.Multiple(() =>
        {
            Assert.That(answer.IsReady, Is.True, answer.Reason);
            Assert.That(answer.Git, Is.Null);
            Assert.That(m_server.Requests, Has.None.Contains("git"));
        });
    }

    [Test]
    public async Task ADamagedGitIsMadeAgainTest()
    {
        string git;
        using (var first = await Preparation(Set()).RunAsync(null, CancellationToken.None, ProofProfileUse.Make))
            git = first.Git!;

        File.AppendAllText(git, " and more");
        using var answer = await Preparation(Set()).RunAsync(null, CancellationToken.None, ProofProfileUse.Make);

        Assert.That(answer.Reason, Is.Empty);
        Assert.That(File.ReadAllText(answer.Git!), Is.EqualTo(ProofProfileGitSample.PROGRAM));
        Assert.That(m_server.Requests.Count(request => request == "/git"), Is.EqualTo(2));
    }

    [Test]
    public async Task AGitThatCannotBeHadIsToldBeforeLeanIsFetchedTest()
    {
        var set = Set();
        m_server.Serve("git", new ProofProfileServerFile(GIT.Archive) { Head = (_, _) => "HTTP/1.1 404 Not Found\nContent-Length: 0" });

        using var answer = await Preparation(set).RunAsync(null, CancellationToken.None, ProofProfileUse.Make);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Fetch), answer.Reason);
            Assert.That(answer.Report.At, Is.EqualTo(ProofProfilePartKind.Git));
            Assert.That(m_server.Requests, Has.None.Contains("toolchain"));
        });
    }

    [Test]
    public async Task AGitOfOtherFilesIsNotHeldTest()
    {
        // The archive is the one pinned; what it unpacks to is not.
        var other = ProofProfileGitSample.Zip(GIT.Files.Select(file => (file.Name, Encoding.UTF8.GetBytes(file.Name == "LICENSE.txt" ? "MIT OR" : file.Text))));
        await RefusedAsync(GIT.Served(m_server, other), ProofProfileFault.Contents, "the unpacked git is not the pinned one");
    }

    [Test]
    public async Task AGitsArchiveIsTakenAsAStrangersTest()
    {
        var text = Encoding.UTF8.GetBytes("text");

        await RefusedAsync(GIT.Served(m_server, ProofProfileGitSample.Zip([("../outside", text)])), ProofProfileFault.Archive, "the part ..");
        await RefusedAsync(GIT.Served(m_server, ProofProfileGitSample.Zip([("a/b", text), ("a", text)])), ProofProfileFault.Archive, "its name is there already");
        await RefusedAsync(GIT.Served(m_server, mostFiles: 2), ProofProfileFault.Archive, "holds more than its 2 files");
        await RefusedAsync(GIT.Served(m_server, text), ProofProfileFault.Archive, "cannot be read to its end");
    }

    #endregion

    #region Disk Tests

    [Test]
    public async Task TheDiskOfTheWholeWorkIsAskedForBeforeAnythingIsFetchedTest()
    {
        var work = new ProofProfileWork(m_folder.In("job"), 5_000_000, IsBeside: true);
        var needed = Needed(Set()) + work.Bytes;

        using (var answer = await Make(Set(), work, _ => needed - 1))
        {
            Assert.Multiple(() =>
            {
                Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Disk));
                Assert.That(answer.Reason, Does.StartWith($"the store's volume has {needed - 1} bytes free, and the profile needs {needed}: ").And.Contain($"{work.Bytes} for the programs' own folder"));
                Assert.That(m_server.Requests, Is.Empty);
            });
        }

        using var enough = await Make(Set(), work, _ => needed);
        Assert.That(enough.IsReady, Is.True, enough.Reason);
    }

    [Test]
    public async Task ALibraryThatIsPutIntoTheStoreLaterIsAskedForNowTest()
    {
        // More than the toolchain and the git need, and less than the library behind them.
        var first = ProofProfileNeed.Of([.. Set().Parts(ProofProfileUse.Make).Select(part => part.Need(_ => 0))]);
        Assert.That(first, Is.LessThan(Needed(Set())));

        using var answer = await Make(Set(), null, _ => first);

        Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Disk));
        Assert.That(m_server.Requests, Is.Empty);
    }

    [Test]
    public async Task AFolderOnAnotherVolumeIsHeldToThatVolumeTest()
    {
        var job = m_folder.In("job");
        var work = new ProofProfileWork(job, 5_000_000, IsBeside: false);
        var needed = Needed(Set());

        using (var answer = await Make(Set(), work, folder => folder == job ? work.Bytes + ProofProfileNeed.MARGIN - 1 : needed))
        {
            Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Disk));
            Assert.That(answer.Reason, Does.StartWith("the volume of the programs' own folder has "));
            Assert.That(m_server.Requests, Is.Empty);
        }

        using var enough = await Make(Set(), work, folder => folder == job ? work.Bytes + ProofProfileNeed.MARGIN : needed);
        Assert.That(enough.IsReady, Is.True, enough.Reason);
    }

    [Test]
    public async Task AProgramThatMeetsAFullDiskIsTheDisksFaultTest()
    {
        m_tools.Before = (running, _) => running == "Unpack" ? "leantar ended with 1: No space left on device (os error 28)" : null;

        using var answer = await Preparation().RunAsync(null, CancellationToken.None);

        Assert.That(answer.Fault, Is.EqualTo(ProofProfileFault.Disk));
    }

    #endregion

    #region Tools

    private ProofProfileSet Set(ProofProfileToolchain? git = null, bool needsGit = true)
    {
        var set = SAMPLE.Served(m_server, git ?? GIT.Served(m_server));

        // The revision of the pinned Lean: its toolchain is the one the server has.
        return set.With(ProofProfileReplay.Release(set.Toolchain.Version, "", "", set.Toolchain.Archive), needsGit);
    }

    private static long Needed(ProofProfileSet set)
    {
        return ProofProfileNeed.Of([.. set.Parts(ProofProfileUse.Make).Concat(set.Made(ProofProfileUse.Make)).Select(part => part.Need(_ => 0))]);
    }

    private Task<ProofProfileAnswer> Make(ProofProfileSet set, ProofProfileWork? work, Func<string, long> free)
    {
        return new ProofProfilePreparation(set, new ProofProfileStore(new ProofProfileRootFixed(m_folder.In("store"))), m_fetcher, m_tools, free, work)
            .RunAsync(null, CancellationToken.None, ProofProfileUse.Make);
    }

    private async Task RefusedAsync(ProofProfileToolchain git, ProofProfileFault fault, string why)
    {
        using var answer = await Preparation(Set(git)).RunAsync(null, CancellationToken.None, ProofProfileUse.Make);

        Assert.That((answer.Fault, answer.Git), Is.EqualTo((fault, (string?)null)), answer.Reason);
        Assert.That(answer.Reason, Does.Contain(why).And.Not.Contain(m_folder.Path));
        Assert.That(Directory.GetFileSystemEntries(m_folder.In("store", "parts")), Is.Empty, "nothing of it is held");
        Assert.That(File.Exists(m_folder.In("store", "staging", "outside")), Is.False);
    }

    #endregion
}
