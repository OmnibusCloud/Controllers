using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Compiled;

/// <summary>
/// The start of a program of the compiled form: on Linux in our bubblewrap (and the scope, where the probe found one)
/// as the full stage's verifications start, bound read-only to the toolchain and to what it reads, writable only in its
/// own folder, with the request's own bounds kept; without means, or on Windows and macOS, as it is.
/// </summary>
[TestFixture]
public sealed class ProofCompiledLaunchTests
{
    #region Constants

    private const string FOLDER = "/job/replay/module-0";
    private const string TOOLCHAIN = "/store/parts/lean";
    private const string LIBRARY = "/store/parts/mathlib/lib";
    private const string FILES = "/job/files";
    private const string ALIASES = FOLDER + "/alias";

    #endregion

    #region Launch Tests

    [Test]
    public void WithoutMeansTheProgramStartsAsItIsTest()
    {
        var request = Request();

        var launch = ProofCompiledLaunch.Of(null, Setup(), request, [LIBRARY, FILES]);

        Assert.Multiple(() =>
        {
            Assert.That(launch.Request, Is.SameAs(request));
            Assert.That(launch.Sandbox, Is.EqualTo(ProofResultWords.NONE));
            Assert.That(launch.Read(new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = 0 }).ExitCode, Is.Zero);
        });
    }

    [Test]
    public void OnLinuxTheProgramRunsInTheSandboxBoundToWhatItReadsTest()
    {
        var launch = ProofCompiledLaunch.Of(new ProofReplayMeans { Bwrap = "/usr/bin/bwrap" }, Setup(), Request(), [LIBRARY, FILES, ALIASES, ""]);
        if (!OperatingSystem.IsLinux())
        {
            Assert.That((launch.Request.Program, launch.Sandbox), Is.EqualTo((TOOLCHAIN + "/bin/leanchecker", ProofResultWords.NONE)), "Windows and macOS keep their own caps");
            return;
        }

        var arguments = launch.Request.Arguments.ToList();
        var readOnly = Pairs(arguments, "--ro-bind").Select(pair => pair.Item1).ToList();
        Assert.Multiple(() =>
        {
            Assert.That((launch.Request.Program, launch.Sandbox), Is.EqualTo(("/usr/bin/bwrap", ProofResultWords.BWRAP)));
            Assert.That(readOnly, Does.Contain(TOOLCHAIN).And.Contain(LIBRARY).And.Contain(FILES), "the toolchain and what it reads, read-only");
            Assert.That(readOnly, Does.Not.Contain(ALIASES), "what lies in its own folder comes with the folder");
            Assert.That(Pairs(arguments, "--bind").Select(pair => pair.Item1), Is.EqualTo(new[] { FOLDER }), "its own folder, the only one it writes");
            Assert.That(arguments.Skip(arguments.IndexOf("--") + 1).TakeLast(2), Is.EqualTo(new[] { TOOLCHAIN + "/bin/leanchecker", "Pro.Main" }));
            Assert.That((launch.Request.ErrorTail, launch.Request.WallCap, launch.Request.MemoryCap), Is.EqualTo((ProofCompiledReplay.ERROR_TAIL, TimeSpan.FromMinutes(5), 1L << 30)),
                "the request's own bounds");
        });
    }

    [Test]
    public void OnLinuxAProgramTheSandboxDidNotStartStartedNothingTest()
    {
        var launch = ProofCompiledLaunch.Of(new ProofReplayMeans { Bwrap = "/usr/bin/bwrap" }, Setup(), Request(), [LIBRARY]);
        if (!OperatingSystem.IsLinux())
            Assert.Ignore("the sandbox is Linux's");

        var read = launch.Read(new ProofProcessResult { Ending = ProofProcessEnding.Exited, ExitCode = 1, ErrorTail = "bwrap: No permissions to create a new namespace" });

        Assert.That((read.Ending, read.StartError), Is.EqualTo((ProofProcessEnding.NotStarted, ProofReplayLaunch.SANDBOX_DID_NOT_START + ": bwrap: No permissions to create a new namespace")));
    }

    #endregion

    #region Tools

    private static ProofLeanSetup Setup()
    {
        return new ProofLeanSetup { Root = TOOLCHAIN, SearchPath = [LIBRARY, FILES] };
    }

    private static ProofProcessRequest Request()
    {
        return new ProofProcessRequest
        {
            Program = TOOLCHAIN + "/bin/leanchecker",
            Arguments = ["Pro.Main"],
            Folder = FOLDER,
            Environment = new Dictionary<string, string> { ["LEAN_PATH"] = LIBRARY + ":" + FILES, ["HOME"] = FOLDER },
            WallCap = TimeSpan.FromMinutes(5),
            MemoryCap = 1L << 30,
            ErrorTail = ProofCompiledReplay.ERROR_TAIL
        };
    }

    private static List<(string, string)> Pairs(List<string> arguments, string option)
    {
        var pairs = new List<(string, string)>();
        for (var index = 0; index < arguments.Count - 2; index++)
        {
            if (arguments[index] == "--")
                break;

            if (arguments[index] == option)
                pairs.Add((arguments[index + 1], arguments[index + 2]));
        }

        return pairs;
    }

    #endregion
}
