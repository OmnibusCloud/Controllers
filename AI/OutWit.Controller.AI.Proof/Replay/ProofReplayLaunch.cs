using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// How the tree of one verification is started under its caps, on each platform:
/// <list type="bullet">
/// <item><b>Linux</b>: in a systemd scope of the user's when the machine has one that holds its
/// memory (<see cref="ProofReplayScope"/>), and inside our bubblewrap when it starts here
/// (<see cref="ProofReplaySandbox"/>); the node's own wall cap and a sampled kill at the memory cap
/// beside them, the scope's memory read from its cgroup (or the tree's processes by their parents
/// when there is no scope). Where neither starts, the program runs as on macOS.</item>
/// <item><b>Windows</b>: in a Job Object that holds the tree's commit and kills it on close, with a
/// watch on the machine's free commit (<see cref="ProofProcessMeterCommit"/>).</item>
/// <item><b>macOS</b>: in its own process group, killed when its sampled resident memory passes the cap.</item>
/// </list>
/// Between the node and the program stand programs of ours (the scope's shell, bubblewrap): a
/// program they report as ended by a signal comes back as an exit of 128 and the signal, which is
/// read back as the signal (<see cref="Read(ProofProcessResult)"/>); and a run whose scope or sandbox never started the
/// program is a program that did not start.
/// </summary>
internal sealed class ProofReplayLaunch
{
    #region Constants

    /// <summary>The lowest exit a wrapping program gives for a signal: 128 and the signal's number.</summary>
    public const int SIGNALED_EXIT = 128;

    /// <summary>The highest signal number read back from an exit.</summary>
    public const int MAX_SIGNAL = 64;

    /// <summary>Why a run whose sandbox never started its program did not start.</summary>
    public const string SANDBOX_DID_NOT_START = "bubblewrap did not start the program";

    /// <summary>Why a run whose scope never started its program did not start.</summary>
    public const string SCOPE_DID_NOT_START = "the systemd scope did not start the program";

    #endregion

    #region Fields

    private readonly ProofProcessMeterScope? m_scope;
    private readonly string m_mark;

    #endregion

    #region Constructors

    private ProofReplayLaunch(ProofProcessRequest request, string sandbox, ProofProcessMeterScope? scope, string mark)
    {
        Request = request;
        Sandbox = sandbox;
        m_scope = scope;
        m_mark = mark;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Makes the start of one program of a verification.
    /// </summary>
    /// <param name="means">What the machine puts around the tree.</param>
    /// <param name="setup">The toolchain and the controller's programs: what the sandbox lets the program read.</param>
    /// <param name="folder">The job's folder: the only one the program may write.</param>
    /// <param name="program">The program, by its full path.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="environment">Its whole environment.</param>
    /// <param name="caps">The caps of the whole tree.</param>
    /// <param name="sink">What takes the program's standard output.</param>
    /// <param name="freeCommit">On Windows, reads the machine's free commit in place of the system; null: the system's.</param>
    /// <param name="reads">More files and folders the program reads, bound read-only beside the toolchain's (the compiled form's
    /// programs: the revision's library, the unpacked files, the exports); null: none.</param>
    /// <returns>The start.</returns>
    public static ProofReplayLaunch Of(ProofReplayMeans means, ProofLeanSetup setup, string folder, string program, IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string> environment, ProofCapsData caps, IProofProcessSink? sink = null, Func<long>? freeCommit = null, IReadOnlyList<string>? reads = null)
    {
        ArgumentNullException.ThrowIfNull(means);
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(caps);

        var wall = TimeSpan.FromSeconds(caps.WallSeconds);
        if (OperatingSystem.IsWindows())
        {
            var growth = Math.Max(0, ProofDegreeMachine.Current().PageFileGrowth);
            return new ProofReplayLaunch(new ProofProcessRequest
            {
                Program = program, Arguments = arguments, Folder = folder, Environment = environment, WallCap = wall, MemoryCap = caps.MemoryBytes,
                Meter = new ProofProcessMeterCommit(ProofReplayCaps.WINDOWS_FREE_COMMIT_FLOOR, growth, freeCommit)
            }, ProofResultWords.NONE, null, "");
        }

        if (OperatingSystem.IsMacOS() || (means.Bwrap.Length == 0 && !means.Scope))
        {
            return new ProofReplayLaunch(new ProofProcessRequest
            {
                Program = program, Arguments = arguments, Folder = folder, Environment = environment, WallCap = wall, MemoryCap = caps.MemoryBytes
            }, ProofResultWords.NONE, null, "");
        }

        return Linux(means, setup, folder, program, arguments, environment, caps, wall, reads ?? []);
    }

    /// <summary>
    /// How a run of the program ended, read through the programs of ours that stood between: an exit
    /// of 128 and a signal's number is that signal; a run whose scope or sandbox never started the
    /// program did not start.
    /// </summary>
    /// <param name="result">How the run ended, as the runner saw it.</param>
    /// <returns>How the program ended.</returns>
    public ProofProcessResult Read(ProofProcessResult result)
    {
        return Read(result, m_scope?.Started, m_mark.Length > 0 ? File.Exists(m_mark) : null);
    }

    /// <summary>
    /// How a run of the program ended, read through the programs of ours that stood between.
    /// </summary>
    /// <param name="result">How the run ended, as the runner saw it.</param>
    /// <param name="scopeStarted">Whether the scope's first process ran; null: there was no scope.</param>
    /// <param name="sandboxStarted">Whether the sandbox's first process wrote its mark; null: there was no sandbox.</param>
    /// <returns>How the program ended.</returns>
    public static ProofProcessResult Read(ProofProcessResult result, bool? scopeStarted, bool? sandboxStarted)
    {
        ArgumentNullException.ThrowIfNull(result);

        // A cap or a cancel of ours is our record, and a program that could not start started nothing.
        if (result.Ending is not (ProofProcessEnding.Exited or ProofProcessEnding.Signaled))
            return result;

        if (scopeStarted == false)
            return NotStarted(result, SCOPE_DID_NOT_START);

        if (sandboxStarted == false)
            return NotStarted(result, SANDBOX_DID_NOT_START);

        if (scopeStarted == null && sandboxStarted == null)
            return result;

        return result is { Ending: ProofProcessEnding.Exited, ExitCode: > SIGNALED_EXIT and <= SIGNALED_EXIT + MAX_SIGNAL }
            ? Copy(result, ProofProcessEnding.Signaled, null, result.ExitCode.Value - SIGNALED_EXIT, result.StartError)
            : result;
    }

    #endregion

    #region Tools

    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    private static ProofReplayLaunch Linux(ProofReplayMeans means, ProofLeanSetup setup, string folder, string program, IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string> environment, ProofCapsData caps, TimeSpan wall, IReadOnlyList<string> reads)
    {
        var mark = "";
        List<string>? sandboxed = null;
        if (means.Bwrap.Length > 0)
        {
            var own = Path.GetFullPath(folder);
            sandboxed = [means.Bwrap, .. ProofReplaySandbox.Arguments(own, [.. new[] { setup.Root }.Concat(setup.Tools).Concat(reads).Select(Path.GetFullPath)], environment, program, arguments)];
            mark = ProofReplaySandbox.MarkOf(own);
        }

        if (!means.Scope)
        {
            return new ProofReplayLaunch(new ProofProcessRequest
            {
                Program = sandboxed![0], Arguments = sandboxed[1..], Folder = folder, Environment = environment, WallCap = wall, MemoryCap = caps.MemoryBytes,
                Meter = new ProofProcessMeterTree()
            }, means.Sandbox, null, mark);
        }

        var unit = ProofReplayScope.NewUnit();
        var record = Path.Combine(folder, ProofReplayScope.RECORD);
        var command = sandboxed ?? ProofReplayScope.Cleared(environment, program, arguments);
        var scope = new ProofProcessMeterScope(unit, record);
        return new ProofReplayLaunch(new ProofProcessRequest
        {
            Program = means.SystemdRun,
            Arguments = ProofReplayScope.Arguments(unit, caps, record, command),
            Folder = folder,
            Environment = ProofReplayScope.Environment(environment),
            WallCap = wall,
            MemoryCap = caps.MemoryBytes,
            Meter = scope
        }, means.Sandbox, scope, mark);
    }

    private static ProofProcessResult NotStarted(ProofProcessResult result, string why)
    {
        var said = result.ErrorTail.Trim();
        return Copy(result, ProofProcessEnding.NotStarted, null, null, said.Length > 0 ? why + ": " + said : why);
    }

    private static ProofProcessResult Copy(ProofProcessResult result, ProofProcessEnding ending, int? exitCode, int? signal, string startError)
    {
        return new ProofProcessResult
        {
            Ending = ending,
            ExitCode = exitCode,
            Signal = signal,
            Seconds = result.Seconds,
            PeakMemory = result.PeakMemory,
            OutputBytes = result.OutputBytes,
            OutputDropped = result.OutputDropped,
            ErrorTail = result.ErrorTail,
            StartError = startError
        };
    }

    #endregion

    #region Properties

    /// <summary>What the runner starts.</summary>
    public ProofProcessRequest Request { get; }

    /// <summary>The sandbox word of the run: <c>bwrap</c> or <c>none</c>.</summary>
    public string Sandbox { get; }

    #endregion
}
