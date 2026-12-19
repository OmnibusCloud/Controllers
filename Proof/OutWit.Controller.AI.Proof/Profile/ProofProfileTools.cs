using System.Globalization;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The toolchain's own programs, each run as every program of the controller is: in a process tree
/// that is ended whole on a cap or a cancel, below normal priority, with an environment that has
/// nothing of the machine's (<see cref="ProofLeanEnvironment"/>).
/// </summary>
internal sealed class ProofProfileTools : IProofProfileTools
{
    #region Constants

    /// <summary>The wall-clock cap of unpacking one batch of packed files: seconds on any machine that can hold the profile.</summary>
    public static readonly TimeSpan UNPACK_CAP = TimeSpan.FromMinutes(15);

    /// <summary>The wall-clock cap of a program's build: the loop's takes seconds to minutes.</summary>
    public static readonly TimeSpan BUILD_CAP = TimeSpan.FromMinutes(30);

    /// <summary>The memory cap of unpacking, of the whole tree.</summary>
    public const long UNPACK_MEMORY = 4L << 30;

    /// <summary>The memory cap of a program's build, of the whole tree.</summary>
    public const long BUILD_MEMORY = 8L << 30;

    /// <summary>
    /// How many modules a program's build compiles at once, whatever the machine's cores: each is a process
    /// that maps Lean's own library, so the figure bounds the build's memory, and the loop's eleven modules
    /// take seconds either way.
    /// </summary>
    public const int BUILD_THREADS = 2;

    private const int SAID = 1024;

    #endregion

    #region IProofProfileTools

    /// <inheritdoc />
    public ProofProfileToolRun Unpack(ProofLeanSetup toolchain, string folder, IReadOnlyList<string> packed, CancellationToken token)
    {
        return Run(toolchain, "leantar", ["-x", .. packed], folder, ProofLeanEnvironment.For(Bare(toolchain), folder, ""), UNPACK_CAP, UNPACK_MEMORY, token);
    }

    /// <inheritdoc />
    public ProofProfileToolRun BuildModule(ProofLeanSetup toolchain, string folder, CancellationToken token)
    {
        var build = ProofLeanPrelude.Build(toolchain, folder, token);
        token.ThrowIfCancellationRequested();
        return new ProofProfileToolRun
        {
            Failure = build.Built ? "" : Fit(build.Said, toolchain, folder), IsDiskFull = !build.Built && ProofProfileDisk.IsFull(build.Said), Seconds = build.Seconds, PeakMemory = build.PeakMemory
        };
    }

    /// <inheritdoc />
    public ProofProfileToolRun BuildLoop(ProofLeanSetup toolchain, string source, string home, string program, CancellationToken token)
    {
        return Build(toolchain, ProofProfileLoopSource.PROGRAM, source, home, program, token);
    }

    /// <inheritdoc />
    public ProofProfileToolRun BuildWhich(ProofLeanSetup toolchain, string source, string home, string program, CancellationToken token)
    {
        return Build(toolchain, ProofProfilePartWhich.NAME, source, home, program, token);
    }

    /// <inheritdoc />
    public ProofProfileToolRun BuildStatementCheck(ProofLeanSetup toolchain, string source, string home, string program, CancellationToken token)
    {
        return Build(toolchain, ProofProfilePartStatementCheck.NAME, source, home, program, token);
    }

    #endregion

    #region Tools

    /// <summary>Builds one program of a folder of sources with <c>lake</c>, and puts it where it is wanted.</summary>
    private static ProofProfileToolRun Build(ProofLeanSetup toolchain, string name, string source, string home, string program, CancellationToken token)
    {
        var environment = new Dictionary<string, string>(ProofLeanEnvironment.For(Bare(toolchain), home, ""), StringComparer.Ordinal)
        {
            // Lake builds with what is in the folder: no cache of the machine's or the user's, no network.
            ["LAKE_CACHE_DIR"] = "",
            ["LAKE_NO_CACHE"] = "true",
            ["LAKE_ARTIFACT_CACHE"] = "false",
            ["LEAN_NUM_THREADS"] = BUILD_THREADS.ToString(CultureInfo.InvariantCulture),
            [ProofLeanEnvironment.LEAN_SYSROOT] = toolchain.Root
        };
        environment.Remove(ProofLeanEnvironment.LEAN_PATH);

        var run = Run(toolchain, "lake", ["build", name], source, environment, BUILD_CAP, BUILD_MEMORY, token);
        if (!run.Succeeded)
            return run;

        var built = Path.Combine(source, ".lake", "build", "bin", Path.GetFileName(program));
        if (!File.Exists(built))
            return new ProofProfileToolRun { Failure = "lake ended well and left no program", Seconds = run.Seconds, PeakMemory = run.PeakMemory };

        File.Move(built, program);
        return run;
    }

    private static ProofProfileToolRun Run(ProofLeanSetup toolchain, string program, IReadOnlyList<string> arguments, string folder, IReadOnlyDictionary<string, string> environment,
        TimeSpan cap, long memory, CancellationToken token)
    {
        var lines = new ProofLeanPreludeLines();
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = Path.Combine(toolchain.Bin, OperatingSystem.IsWindows() ? program + ".exe" : program),
            Arguments = arguments,
            Folder = folder,
            Environment = environment,
            WallCap = cap,
            MemoryCap = memory
        }, lines, token);
        token.ThrowIfCancellationRequested();

        var failure = process.Ending switch
        {
            ProofProcessEnding.Exited when process.ExitCode == 0 => "",
            ProofProcessEnding.Exited => $"{program} ended with {process.ExitCode}: {Fit(lines.Text + process.ErrorTail, toolchain, folder)}",
            ProofProcessEnding.Signaled => $"{program} died by the signal {process.Signal}: {Fit(process.ErrorTail, toolchain, folder)}",
            ProofProcessEnding.TimedOut => $"{program} did not end within {cap.TotalMinutes:F0} minutes",
            ProofProcessEnding.MemoryCapped => $"{program} took more than {memory >> 30} GiB of memory",
            _ => $"{program} could not be started"
        };
        return new ProofProfileToolRun
        {
            Failure = failure, IsDiskFull = failure.Length > 0 && ProofProfileDisk.IsFull(lines.Text + process.ErrorTail), Seconds = process.Seconds, PeakMemory = process.PeakMemory
        };
    }

    /// <summary>The toolchain alone: none of these programs is to find a module of the profile.</summary>
    private static ProofLeanSetup Bare(ProofLeanSetup toolchain)
    {
        return new ProofLeanSetup { Root = toolchain.Root };
    }

    /// <summary>The end of what a program said, without the machine's folders.</summary>
    private static string Fit(string said, ProofLeanSetup toolchain, string folder)
    {
        var text = said.Trim();
        var end = text.Length > 8 * SAID ? text[^(8 * SAID)..] : text;
        var fit = ProofCheckMessages.Normalise(end, ProofCheckRoots.For(Bare(toolchain), folder, ""), 8 * SAID).ReplaceLineEndings(" ");
        if (fit.Length <= SAID)
            return fit;

        var from = fit.Length - SAID;
        return fit[(char.IsLowSurrogate(fit[from]) ? from + 1 : from)..];
    }

    #endregion
}
