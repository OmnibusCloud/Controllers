using System.Diagnostics;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled.Real;

/// <summary>
/// <c>Proof.MakeProfile</c> on a machine that cannot do it, with nothing of the machine stood in for: one whose git the
/// workflow put away (on macOS with Apple's developer tools, so that the stub in <c>/usr/bin</c> is all there is), and one
/// whose folders are on a volume that holds the toolchain and not the work after it. Each says so in moments, with
/// its own word, and fetches nothing.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[Category(ProofCompiledRig.REFUSED)]
[NonParallelizable]
public sealed class ProofProfileRefusedRealTests
{
    #region Constants

    /// <summary>The variable that names a folder on a small volume.</summary>
    public const string SMALL_VARIABLE = "PROOF_COMPILED_SMALL";

    /// <summary>How long a machine may take to say no.</summary>
    private static readonly TimeSpan AT_ONCE = TimeSpan.FromSeconds(15);

    #endregion

    #region Refusal Tests

    [Test]
    [Platform("Linux,MacOsX")]
    public async Task AMachineWithoutAGitSaysSoAtOnceTest()
    {
        if (Environment.GetEnvironmentVariable(ProofCompiledRig.GIT_VARIABLE) != ProofCompiledRig.NO_GIT)
            Unset(ProofCompiledRig.GIT_VARIABLE);

        using var folder = new ProofProfileFolder();

        var (made, requests, seconds) = await MakeAsync(folder.In("store"), folder.In("job"), null);

        Assert.Multiple(() =>
        {
            Assert.That((made.FaultCode, made.FaultMessage), Is.EqualTo((ProofResultWords.PROFILE_UNAVAILABLE, ProofNodeFaults.NO_GIT)));
            Assert.That(requests, Is.Empty);
            Assert.That(seconds, Is.LessThan(AT_ONCE.TotalSeconds));
        });
    }

    [Test]
    [Platform("Linux")]
    public async Task AVolumeThatHoldsTheToolchainAndNotTheWorkIsRefusedAtOnceTest()
    {
        if (Environment.GetEnvironmentVariable(SMALL_VARIABLE) is not { Length: > 0 } small)
        {
            Unset(SMALL_VARIABLE);
            return;
        }

        var free = ProofProfileDisk.Free(small);
        TestContext.Out.WriteLine($"the small volume has {free} bytes free");

        var (made, requests, seconds) = await MakeAsync(Path.Combine(small, "store"), Path.Combine(small, "job"), (_, _) => new ProofProfilePrograms { Git = "git", Curl = "curl" });

        Assert.Multiple(() =>
        {
            Assert.That((made.FaultCode, made.FaultMessage), Is.EqualTo((ProofResultWords.DISK_INSUFFICIENT, ProofNodeFaults.DISK)));
            Assert.That(requests, Has.Count.EqualTo(1), "the release's description alone");
            Assert.That(ProofProfileDisk.Free(small), Is.EqualTo(free).Within(1 << 20));
            Assert.That(seconds, Is.LessThan(AT_ONCE.TotalSeconds));
        });
    }

    #endregion

    #region Tools

    /// <summary>The making of the <c>check</c> profile's own revision, whose release a server here describes as GitHub does.</summary>
    private static async Task<(ProofProfileMadeData Made, IReadOnlyList<string> Requests, double Seconds)> MakeAsync(string store, string job,
        Func<string, CancellationToken, ProofProfilePrograms>? programs)
    {
        using var server = new ProofProfileServer();
        var described = server.Serve("release.json", new ProofProfileServerFile(JsonSerializer.SerializeToUtf8Bytes(new
        {
            assets = new[] { ProofProfilePlatforms.WIN_X64, ProofProfilePlatforms.LINUX_X64, ProofProfilePlatforms.OSX_ARM64 }.Select(platform => ProofProfilePins.Toolchain(platform)!.Archive)
                .Select(archive => new { name = archive.Url[(archive.Url.LastIndexOf('/') + 1)..], size = archive.Bytes, digest = "sha256:" + archive.Sha256, browser_download_url = archive.Url })
        })));
        var log = new ProofTestLogger();
        var node = new ProofNode(new ProofProfileRootFixed(store), new ProofNodeSettings { Programs = programs });
        Directory.CreateDirectory(job);
        var request = new ProofProfileRequestData
        {
            Ticket = ProofTickets.New(), RequiredControllerVersion = ControllerBuildInfo.VERSION, Lean = ProofProfilePins.LEAN_VERSION, LeanGithash = ProofProfilePins.LEAN_GITHASH,
            Mathlib = ProofProfilePins.MATHLIB_COMMIT
        };

        var watch = Stopwatch.StartNew();
        var made = await new ProofProfileMakeTask(node, new ProofTestBlobService(Path.Combine(job, "blobs")), log, described).RunAsync(request, job, null, CancellationToken.None);
        TestContext.Out.WriteLine($"{made.FaultCode}: {made.FaultMessage} ({watch.Elapsed.TotalSeconds:F2} s); the log:\n{log.Text}");
        return (made, server.Requests, watch.Elapsed.TotalSeconds);
    }

    private static void Unset(string variable)
    {
        var message = $"A machine that cannot make a profile is one the workflow sets up ({variable}).";
        if (ProofTestPaths.OnBuildServer)
            Assert.Fail(message);

        Assert.Ignore(message);
    }

    #endregion
}
