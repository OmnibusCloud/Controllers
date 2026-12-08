using System.Text.Json;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Lean.Real;

namespace OutWit.Controller.AI.Proof.Tests.Replay.Real;

/// <summary>
/// Our sandbox on a Linux runner, as the machine allows it: the means a node finds are the ones the
/// runner was set up with (bubblewrap where user namespaces are allowed, none with its reason where they
/// are refused; a systemd scope of the user's where the user has one), and the diagnostics say so in
/// fixed words; and from inside the sandbox a probe finds no network, nothing of <c>/run</c> and nothing
/// of the home folder but the path to the job's folder, while the job's folder is there to write.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofReplayRealNode.CATEGORY)]
[Category(ProofReplayRealNode.SANDBOX)]
[NonParallelizable]
public sealed class ProofReplaySandboxRealTests
{
    #region Constants

    /// <summary>Whether the runner was set up with a systemd scope of the user's: <c>scope</c> or <c>none</c>.</summary>
    public const string SCOPE_VARIABLE = "PROOF_REPLAY_SCOPE";

    private const string PYTHON = "/usr/bin/python3";

    /// <summary>The probe: what it tries, and how each try ended; it prints names and counts, never what it read.</summary>
    private const string PROBE = """
        import json, os, socket, sys
        found = {}
        def attempt(name, action):
            try:
                found[name] = "allowed:" + str(action())
            except Exception as error:
                found[name] = "blocked:" + type(error).__name__
        def connect():
            with socket.create_connection(("1.1.1.1", 80), timeout=5):
                return "connected"
        attempt("tcp", connect)
        attempt("dns", lambda: socket.getaddrinfo("example.com", 80)[0][0])
        attempt("run", lambda: len(os.listdir("/run")))
        attempt("sentinel", lambda: len(open(sys.argv[1]).read()))
        attempt("home", lambda: len(os.listdir(sys.argv[2])))
        attempt("write", lambda: open(os.path.join(os.getcwd(), "written.txt"), "w").write("x"))
        print(json.dumps(found))
        """;

    #endregion

    #region Means Tests

    [Test]
    public void TheMeansAreTheOnesTheRunnerWasSetUpWithTest()
    {
        var node = ProofReplayRealNode.Require();
        RequireLinux();

        var means = node.Node.Means();
        var diagnostics = node.Node.Diagnostics();
        TestContext.Out.WriteLine($"sandbox {means.Sandbox}, scope {means.Scope}: {means.Problem()}; the probes said: {string.Join(" | ", ProofReplayProbe.LastSaid())}");
        ProofReplayRealNode.Keep("means.txt", $"sandbox={means.Sandbox} scope={means.Scope} problem=\"{means.Problem()}\"\n");

        Assert.Multiple(() =>
        {
            if (ProofReplayRealNode.Sandbox.Length > 0)
                Assert.That(means.Sandbox, Is.EqualTo(ProofReplayRealNode.Sandbox));

            if (Environment.GetEnvironmentVariable(SCOPE_VARIABLE) is { Length: > 0 } scope)
                Assert.That(means.Scope, Is.EqualTo(scope == "scope"), means.ScopeProblem);

            Assert.That(diagnostics.Sandbox, Is.EqualTo(means.Sandbox));
            Assert.That(means.Sandbox == ProofResultWords.BWRAP || means.BwrapProblem == ProofReplayProbe.BWRAP_REFUSED || means.BwrapProblem == ProofReplayProbe.NO_BWRAP,
                Is.True, "a node without the sandbox says why: " + means.BwrapProblem);
            Assert.That(diagnostics.SandboxProblem, Does.Not.Contain("/").And.Not.Contain(node.Work), "fixed words, no path");
        });
    }

    #endregion

    #region Probe Tests

    [Test]
    public async Task FromInsideTheSandboxTheNetworkRunAndTheHomeFolderAreOutOfReachTest()
    {
        var node = ProofReplayRealNode.Require();
        RequireLinux();
        var means = node.Node.Means();
        if (means.Sandbox != ProofResultWords.BWRAP)
        {
            if (ProofReplayRealNode.Sandbox == ProofResultWords.BWRAP)
                Assert.Fail("the runner was set up with bubblewrap, and the node found none: " + means.BwrapProblem);

            Assert.Pass("no sandbox on this runner, as it was set up: " + means.BwrapProblem);
        }

        var setup = await node.SetupAsync();
        var home = Environment.GetEnvironmentVariable("HOME")!;
        var sentinel = Path.Combine(home, "proof-sandbox-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(sentinel, "the home folder");
        var folder = Path.Combine(node.Work, "probe-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(folder);
        try
        {
            var outside = Probe(new ProofReplayMeans(), setup, folder, sentinel, home);
            var inside = Probe(means, setup, folder, sentinel, home);
            ProofReplayRealNode.Keep("probe.txt", $"outside {JsonSerializer.Serialize(outside)}\ninside {JsonSerializer.Serialize(inside)}\n");

            Assert.Multiple(() =>
            {
                Assert.That(outside["sentinel"], Does.StartWith("allowed"), "the control reads the home folder");
                Assert.That(outside["run"], Does.StartWith("allowed"));
                Assert.That(inside["tcp"], Does.StartWith("blocked"), "no network");
                Assert.That(inside["dns"], Does.StartWith("blocked"));
                Assert.That(inside["run"], Does.StartWith("blocked"), "nothing of /run");
                Assert.That(inside["sentinel"], Does.StartWith("blocked"), "nothing of the home folder");
                Assert.That(inside["home"], Is.EqualTo("blocked:FileNotFoundError").Or.EqualTo("allowed:1"), "the home folder is absent, or holds the path to the job's folder alone");
                Assert.That(inside["write"], Does.StartWith("allowed"), "the job's folder is there to write");
            });
        }
        finally
        {
            File.Delete(sentinel);
            OutWit.Controller.AI.Proof.Node.ProofNodeFolders.Remove(folder);
        }
    }

    #endregion

    #region Tools

    private static void RequireLinux()
    {
        if (!OperatingSystem.IsLinux())
            Assert.Ignore("the sandbox of the full stage is Linux's");
    }

    private static Dictionary<string, string> Probe(ProofReplayMeans means, OutWit.Controller.AI.Proof.Lean.ProofLeanSetup setup, string folder, string sentinel, string home)
    {
        var output = new ProofConfirmOutput();
        var environment = new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin", ["HOME"] = folder };
        var launch = ProofReplayLaunch.Of(means, setup, folder, PYTHON, ["-I", "-c", PROBE, sentinel, home], environment, new ProofCapsData { MemoryBytes = 1L << 30, WallSeconds = 120 });
        var process = launch.Read(ProofProcessRunner.Run(launch.Request, output));
        TestContext.Out.WriteLine($"{launch.Sandbox}: {process.Ending}, exit {process.ExitCode}: {string.Join(" ", output.Lines)} {process.ErrorTail}");
        Assert.That(process.Ending, Is.EqualTo(ProofProcessEnding.Exited), process.StartError + process.ErrorTail);
        return JsonSerializer.Deserialize<Dictionary<string, string>>(output.Lines[^1])!;
    }

    #endregion
}
