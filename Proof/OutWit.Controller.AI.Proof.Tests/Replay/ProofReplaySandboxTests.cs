using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// What is put around a verification's tree, as arguments: our bubblewrap unshares everything, clears
/// the environment, lends the system's programs, the toolchain and the controller's programs read-only
/// and the job's folder writable, and nothing of <c>/run</c> or the home folder; the scope holds the
/// tree to its memory cap with no swap, and to its wall cap and a minute, and lets its first process
/// live to write the kernel's counts. A node without either says why in fixed words, and runs under the
/// caps alone. What stands between the node and the program is read through: a signal comes back as a
/// signal, and a scope or a sandbox that never started the program is a program that did not start.
/// </summary>
[TestFixture]
public sealed class ProofReplaySandboxTests
{
    #region Constants

    private const string FOLDER = "/var/lib/node/temp/proof-verification-1";
    private const string TOOLCHAIN = "/var/lib/node/cache/proof-store/parts/lean-4.36.0/files";
    private const string TOOLS = "/var/lib/node/cache/proof-store/parts/which-1/files";
    private const string PROGRAM = TOOLCHAIN + "/bin/nanoda_bin";

    #endregion

    #region Sandbox Tests

    [Test]
    public void TheSandboxUnsharesEverythingAndClearsTheEnvironmentTest()
    {
        var arguments = Sandbox();

        Assert.Multiple(() =>
        {
            Assert.That(arguments.Take(4), Is.EqualTo(new[] { "--unshare-all", "--die-with-parent", "--new-session", "--clearenv" }));
            Assert.That(arguments, Does.Not.Contain("--share-net"));
            Assert.That(Pairs(arguments, "--setenv"), Is.EquivalentTo(new[] { ("HOME", FOLDER), ("PATH", TOOLCHAIN + "/bin") }), "the program's variables, and no other");
        });
    }

    [Test]
    public void TheSandboxLendsTheSystemTheToolchainReadOnlyAndTheJobsFolderWritableTest()
    {
        var arguments = Sandbox();

        Assert.Multiple(() =>
        {
            Assert.That(Pairs(arguments, "--ro-bind"), Is.EquivalentTo(new[]
            {
                ("/usr", "/usr"), ("/etc/ld.so.cache", "/etc/ld.so.cache"), ("/etc/alternatives", "/etc/alternatives"), ("/lib32", "/lib32"), (TOOLCHAIN, TOOLCHAIN), (TOOLS, TOOLS)
            }));
            Assert.That(Pairs(arguments, "--bind"), Is.EqualTo(new[] { (FOLDER, FOLDER) }), "the job's folder is the only one it writes");
            Assert.That(Pairs(arguments, "--symlink"), Is.EquivalentTo(new[] { ("usr/bin", "/bin"), ("usr/lib", "/lib"), ("usr/lib64", "/lib64"), ("usr/sbin", "/sbin") }));
            Assert.That(arguments, Does.Contain("--proc").And.Contain("--dev").And.Contain("--tmpfs"));
        });
    }

    [Test]
    public void NothingOfRunOrTheHomeFolderIsLentTest()
    {
        var lent = Pairs(Sandbox(), "--ro-bind").Concat(Pairs(Sandbox(), "--bind")).Select(pair => pair.Item1).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(lent, Has.None.StartsWith("/run"));
            Assert.That(lent, Has.None.StartsWith("/home"));
            Assert.That(lent, Has.None.StartsWith("/root"));
            Assert.That(lent, Has.None.EqualTo("/"));
            Assert.That(lent, Has.None.EqualTo("/etc"));
        });
    }

    [Test]
    public void TheProgramStartsBehindAShellThatWritesTheMarkTest()
    {
        var arguments = Sandbox();
        var start = arguments.IndexOf("--");

        Assert.That(arguments.Skip(start + 1), Is.EqualTo(new[]
        {
            ProofReplaySandbox.SHELL, "-c", ProofReplaySandbox.STARTER, FOLDER + "/" + ProofReplaySandbox.MARK, PROGRAM, FOLDER + "/nanoda.json"
        }));
    }

    #endregion

    #region Scope Tests

    [Test]
    public void TheScopeHoldsTheMemoryAndTheWallAndLetsItsFirstProcessWriteTest()
    {
        var caps = new ProofCapsData { MemoryBytes = 14_536_000_000, WallSeconds = 4954 };
        var arguments = ProofReplayScope.Arguments("wit-proof-0123", caps, FOLDER + "/" + ProofReplayScope.RECORD, [PROGRAM, "config"]);

        Assert.Multiple(() =>
        {
            Assert.That(arguments.Take(5), Is.EqualTo(new[] { "--user", "--scope", "--quiet", "--collect", "--unit=wit-proof-0123" }));
            Assert.That(Pairs(arguments, "-p").Select(pair => pair.Item1), Is.EqualTo(new[] { "MemoryMax=14536000000", "MemorySwapMax=0", "RuntimeMaxSec=5014", "OOMPolicy=continue" }));
            Assert.That(arguments.Skip(arguments.IndexOf("--") + 1), Is.EqualTo(new[]
            {
                ProofReplayScope.SHELL, "-c", ProofReplayScope.HOLDER, ProofReplayScope.HOLDER_NAME, FOLDER + "/" + ProofReplayScope.RECORD, PROGRAM, "config"
            }));
            Assert.That(ProofReplayScope.HOLDER, Does.Contain("memory.events").And.Contain("oom_kill").And.Contain("exit $s"));
        });
    }

    [Test]
    public void AProgramWithoutAMemoryCapIsHeldByAScopeWithoutABoundTest()
    {
        var arguments = ProofReplayScope.Arguments("wit-proof-0123", new ProofCapsData { MemoryBytes = 0, WallSeconds = 600 }, FOLDER + "/" + ProofReplayScope.RECORD, [PROGRAM]);

        Assert.That(Pairs(arguments, "-p").Select(pair => pair.Item1).First(), Is.EqualTo("MemoryMax=" + ProofReplayScope.NO_MEMORY_MAX), "never MemoryMax=0, which ends the tree at once");
    }

    [Test]
    public void WithoutASandboxTheProgramGetsAClearedEnvironmentInTheScopeTest()
    {
        var command = ProofReplayScope.Cleared(new Dictionary<string, string> { ["PATH"] = "/x/bin", ["HOME"] = FOLDER }, PROGRAM, ["config"]);
        var environment = ProofReplayScope.Environment(new Dictionary<string, string> { ["PATH"] = "/x/bin" }, name => name == "XDG_RUNTIME_DIR" ? "/run/user/1001" : null);

        Assert.Multiple(() =>
        {
            Assert.That(command, Is.EqualTo(new[] { ProofReplayScope.ENV, "-i", "HOME=" + FOLDER, "PATH=/x/bin", PROGRAM, "config" }));
            Assert.That(environment, Is.EquivalentTo(new Dictionary<string, string> { ["PATH"] = "/x/bin", ["XDG_RUNTIME_DIR"] = "/run/user/1001" }));
        });
    }

    [Test]
    public void TheTreeIsMeasuredByWhatItsPlatformHoldsTheCapAgainstTest()
    {
        var launch = ProofReplayLaunch.Of(new ProofReplayMeans(), new ProofLeanSetup { Root = TOOLCHAIN }, FOLDER, PROGRAM, [], new Dictionary<string, string>(),
            new ProofCapsData { MemoryBytes = 1L << 30, WallSeconds = 60 });

        var expected = OperatingSystem.IsWindows() ? typeof(ProofProcessMeterCommit) : OperatingSystem.IsMacOS() ? typeof(ProofProcessMeterFootprint) : null;
        Assert.Multiple(() =>
        {
            Assert.That(launch.Request.Meter?.GetType(), Is.EqualTo(expected), "Linux without a scope samples the resident memory of the group");
            Assert.That(launch.Request.MemoryCap, Is.EqualTo(1L << 30));
        });
    }

    [Test]
    public void AScopesUnitNamesNothingOfTheMachineTest()
    {
        var first = ProofReplayScope.NewUnit();

        Assert.Multiple(() =>
        {
            Assert.That(first, Does.Match("^wit-proof-[0-9a-f]{24}$"));
            Assert.That(ProofReplayScope.NewUnit(), Is.Not.EqualTo(first));
        });
    }

    [Test]
    public void TheScopesRecordSaysWhetherItRanAndWhetherTheCapActedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofProcessMeterScope.Read(["started", "oom_kill 0", "oom_group_kill 0"]), Is.EqualTo((true, false)));
            Assert.That(ProofProcessMeterScope.Read(["started", "oom_kill 1", "oom_group_kill 0"]), Is.EqualTo((true, true)));
            Assert.That(ProofProcessMeterScope.Read(["started", "oom_group_kill 2"]), Is.EqualTo((true, true)));
            Assert.That(ProofProcessMeterScope.Read([]), Is.EqualTo((false, false)));
            Assert.That(ProofProcessMeterScope.Count("anon 123456", "anon"), Is.EqualTo(123456));
            Assert.That(ProofProcessMeterScope.Count("anon_thp 9", "anon"), Is.EqualTo(-1));
            Assert.That(ProofProcessMeterScope.Count("oom_kill", "oom_kill"), Is.EqualTo(-1));
        });
    }

    [Test]
    public void ATreeIsFoundByItsProcessesParentsTest()
    {
        var processes = new Dictionary<int, int> { [10] = 1, [11] = 10, [12] = 11, [13] = 1, [14] = 12, [15] = 13 };

        Assert.Multiple(() =>
        {
            Assert.That(ProofProcessMeterTree.Below(10, processes), Is.EquivalentTo(new[] { 10, 11, 12, 14 }));
            Assert.That(ProofProcessMeterTree.Below(99, processes), Is.Empty);
        });
    }

    #endregion

    #region Fallback Tests

    [TestCase("bwrap: setting up uid map: Permission denied", ProofReplayProbe.BWRAP_REFUSED)]
    [TestCase("bwrap: No permissions to create new namespace, likely because the kernel does not allow non-privileged user namespaces.", ProofReplayProbe.BWRAP_REFUSED)]
    [TestCase("bwrap: Can't find source path /nowhere: No such file or directory", ProofReplayProbe.BWRAP_FAILED)]
    public void ASandboxThatDoesNotStartSaysWhyInFixedWordsTest(string said, string words)
    {
        Assert.That(ProofReplayProbe.BwrapWords(said), Is.EqualTo(words));
    }

    [TestCase("Failed to connect to bus: No medium found", ProofReplayProbe.NO_USER_SYSTEMD)]
    [TestCase("Failed to start transient scope unit: Unit wit-proof-x.scope already exists.", ProofReplayProbe.SCOPE_FAILED)]
    public void AScopeThatDoesNotStartSaysWhyInFixedWordsTest(string said, string words)
    {
        Assert.That(ProofReplayProbe.ScopeWords(said), Is.EqualTo(words));
    }

    [Test]
    public void TheWordsOfAMissingMeanNameNoPathTest()
    {
        var means = new ProofReplayMeans { BwrapProblem = ProofReplayProbe.BWRAP_REFUSED, ScopeProblem = ProofReplayProbe.NO_USER_SYSTEMD };

        Assert.Multiple(() =>
        {
            Assert.That(means.Sandbox, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(means.Scope, Is.False);
            Assert.That(means.Problem(), Is.EqualTo(ProofReplayProbe.BWRAP_REFUSED + "; " + ProofReplayProbe.NO_USER_SYSTEMD));
            Assert.That(means.Problem(), Does.Not.Contain("/").And.Not.Contain("\\"));
            Assert.That(new ProofReplayMeans { Bwrap = "/usr/bin/bwrap", SystemdRun = "/usr/bin/systemd-run" }.Problem(), Is.Empty);
            Assert.That(new ProofReplayMeans { Bwrap = "/usr/bin/bwrap" }.Sandbox, Is.EqualTo(ProofResultWords.BWRAP));
        });
    }

    [Test]
    public void ThisPlatformsMeansAreWhatItCanHoldTest()
    {
        using var folder = new Profile.ProofProfileFolder();
        var means = ProofReplayProbe.Read(folder.Path);
        TestContext.Out.WriteLine($"sandbox {means.Sandbox}, scope {means.Scope}: {means.Problem()}; the probes said: {string.Join(" | ", ProofReplayProbe.LastSaid())}");

        Assert.Multiple(() =>
        {
            if (!OperatingSystem.IsLinux())
            {
                Assert.That(means.Sandbox, Is.EqualTo(ProofResultWords.NONE));
                Assert.That(means.Scope, Is.False);
                Assert.That(means.BwrapProblem, Is.EqualTo(ProofReplayMeans.LINUX_ONLY));
            }

            Assert.That(means.Sandbox == ProofResultWords.BWRAP || means.BwrapProblem.Length > 0, "a node without the sandbox says why");
            Assert.That(means.Problem(), Does.Not.Contain(folder.Path));
            Assert.That(Directory.GetFileSystemEntries(folder.Path), Is.Empty, "a probe leaves nothing behind");
        });
    }

    #endregion

    #region Reading Tests

    [Test]
    public void ASignalComesBackAsASignalThroughWhatStoodBetweenTest()
    {
        var killed = new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = 134, ErrorTail = "overflowed" };

        var read = ProofReplayLaunch.Read(killed, scopeStarted: true, sandboxStarted: true);
        var plain = ProofReplayLaunch.Read(killed, scopeStarted: null, sandboxStarted: null);

        Assert.Multiple(() =>
        {
            Assert.That((read.Ending, read.ExitCode, read.Signal), Is.EqualTo((ProofProcessEnding.Signaled, (int?)null, (int?)6)));
            Assert.That(read.ErrorTail, Is.EqualTo("overflowed"));
            Assert.That((plain.Ending, plain.ExitCode, plain.Signal), Is.EqualTo((ProofProcessEnding.Exited, (int?)134, (int?)null)), "a program run alone keeps its own exit");
            Assert.That(ProofReplayLaunch.Read(Exited(101), true, null).ExitCode, Is.EqualTo(101), "an exit of the program's is its own");
            Assert.That(ProofReplayLaunch.Read(Exited(128), null, true).Ending, Is.EqualTo(ProofProcessEnding.Exited));
            Assert.That(ProofReplayLaunch.Read(Exited(193), null, true).Ending, Is.EqualTo(ProofProcessEnding.Exited));
        });
    }

    [Test]
    public void AScopeOrASandboxThatNeverStartedTheProgramIsAProgramThatDidNotStartTest()
    {
        var scope = ProofReplayLaunch.Read(Exited(1), scopeStarted: false, sandboxStarted: null);
        var sandbox = ProofReplayLaunch.Read(Exited(1), scopeStarted: true, sandboxStarted: false);

        Assert.Multiple(() =>
        {
            Assert.That(scope.Ending, Is.EqualTo(ProofProcessEnding.NotStarted));
            Assert.That(scope.StartError, Does.StartWith(ProofReplayLaunch.SCOPE_DID_NOT_START));
            Assert.That(sandbox.Ending, Is.EqualTo(ProofProcessEnding.NotStarted));
            Assert.That(sandbox.StartError, Does.StartWith(ProofReplayLaunch.SANDBOX_DID_NOT_START));
        });
    }

    [Test]
    public void OurOwnStopIsKeptWhateverStoodBetweenTest()
    {
        var capped = new ProofProcessResult { Ending = ProofProcessEnding.MemoryCapped, ExitCode = 137 };

        Assert.That(ProofReplayLaunch.Read(capped, scopeStarted: false, sandboxStarted: false), Is.SameAs(capped));
    }

    #endregion

    #region Tools

    private static List<string> Sandbox()
    {
        var links = new Dictionary<string, string> { ["/bin"] = "usr/bin", ["/sbin"] = "usr/sbin", ["/lib"] = "usr/lib", ["/lib64"] = "usr/lib64" };
        var present = new HashSet<string> { "/etc/ld.so.cache", "/etc/alternatives", "/lib32" };
        return ProofReplaySandbox.Arguments(FOLDER, [TOOLCHAIN, TOOLS, TOOLCHAIN], new Dictionary<string, string> { ["PATH"] = TOOLCHAIN + "/bin", ["HOME"] = FOLDER },
            PROGRAM, [FOLDER + "/nanoda.json"], path => links.GetValueOrDefault(path), present.Contains);
    }

    /// <summary>The two arguments behind every one of an option.</summary>
    private static List<(string, string)> Pairs(List<string> arguments, string option)
    {
        var pairs = new List<(string, string)>();
        for (var index = 0; index < arguments.Count; index++)
        {
            if (arguments[index] == "--")
                break;

            if (arguments[index] != option)
                continue;

            pairs.Add(option == "-p" ? (arguments[index + 1], "") : (arguments[index + 1], arguments[index + 2]));
            index += option == "-p" ? 1 : 2;
        }

        return pairs;
    }

    private static ProofProcessResult Exited(int code)
    {
        return new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = code };
    }

    #endregion
}
