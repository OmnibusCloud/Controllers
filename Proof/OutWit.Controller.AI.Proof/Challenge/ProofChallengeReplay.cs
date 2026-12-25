using System.Diagnostics;
using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// The export of a <c>replay</c> challenge on the revision's profile, as a reader makes it again from the certificate:
/// each module written verbatim under its name (<c>A/B/C.lean</c> below a folder of its own) and elaborated in order by
/// the revision's own <c>lean</c> with the challenge's options and thread stack, writing its compiled module beside it,
/// with the revision's library and the folders of the earlier modules on its search path; then the revision's exporter
/// on the last module with the names the comparator exports (<see cref="ProofChallengeExportRun"/>), and the export held
/// to the structural pre-check.
/// <para>
/// Lean elaborates a module as the file says: a file that starts with <c>module</c> as a module of Lean's module system
/// (its imports give their public part only, and its compiled module is written in the module system's parts), any
/// other as a plain file, each under the module name its path gives, the challenge's own. A module of the module system
/// whose parts Lean did not write was not elaborated as one: the copy has crashed, never a verdict on the challenge.
/// </para>
/// <para>
/// The text is the job owner's: on Linux every program runs in our bubblewrap inside the user's systemd scope where the
/// machine has them, by the probe and the mark of the compiled form's programs (<see cref="ProofCompiledLaunch"/>),
/// bound read-only to exactly what it reads (the revision's toolchain and library, the folders of the earlier modules)
/// and writable only in its own folder; elsewhere under the process runner's caps. A module that gives an error does
/// not elaborate on the profile: a <c>challenge_error</c> with Lean's first error, normalised, and no export. An error of
/// its header that says a file of the library could not be read is none of the challenge's: the machine had not the
/// memory for the import (<see cref="ProofLeanReadFailures"/>), and the copy has crashed, after a second run as the
/// programs of a <c>check</c> have one (<see cref="ProofLeanRetry"/>). Each process takes its share of the machine from
/// the admission as one that begins with the import, and runs under the copy's caps; nothing here throws for what a
/// program does. A machine that has not the memory or the disk is the node's fault, and thrown.
/// </para>
/// </summary>
internal static class ProofChallengeReplay
{
    #region Constants

    /// <summary>The export's file, in the folder.</summary>
    public const string FILE = "challenge.ndjson";

    /// <summary>The folder of a module, below the challenge's folder: the word and the module's place, from 0.</summary>
    public const string MODULE_FOLDER = "module-";

    /// <summary>The exporter's own folder, below the challenge's folder.</summary>
    public const string EXPORT_FOLDER = "export";

    /// <summary>The parts of a compiled module of Lean's module system beside its <c>.olean</c>, which an export reads.</summary>
    public static readonly string[] MODULE_SYSTEM_PARTS = [".olean.server", ".olean.private"];

    private const string JSON = "--json";
    private const string OUTPUT = "-o";
    private const string OPTION = "-D";
    private const string STACK = "--tstack=";
    private const string OLEAN = ".olean";

    private static readonly UTF8Encoding UTF8 = new(encoderShouldEmitUTF8Identifier: false);

    #endregion

    #region Functions

    /// <summary>
    /// Elaborates the challenge's modules and exports the last.
    /// </summary>
    /// <param name="revision">The revision's toolchain and library.</param>
    /// <param name="request">The challenge and its bounds.</param>
    /// <param name="admission">The admission every process takes its share from.</param>
    /// <param name="token">Ends every program.</param>
    /// <returns>What it came to.</returns>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    /// <exception cref="ProofPackageException">The machine has not the memory for a program.</exception>
    /// <exception cref="IOException">A module's text or the export could not be written to the folder.</exception>
    public static ProofChallengeReplayResult Run(ProofLeanSetup revision, ProofChallengeReplayRequest request, ProofDegreeAdmission admission, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(revision);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(admission);

        Directory.CreateDirectory(request.Folder);
        var roots = ProofCheckRoots.For(revision, request.Folder, request.Folder);
        var cost = new ProofChallengeCost();
        var folders = new List<string>();

        for (var place = 0; place < request.Modules.Count; place++)
        {
            var module = request.Modules[place];
            var own = Path.Combine(request.Folder, MODULE_FOLDER + place.ToString(CultureInfo.InvariantCulture));
            var relative = ProofChallengeModules.RelativePath(module.Name);
            var clock = new Stopwatch();
            var (ended, _) = ProofLeanRetry.Run(() =>
            {
                clock.Restart();
                Fresh(own);
                var source = Path.Combine(own, relative + ".lean");
                Directory.CreateDirectory(Path.GetDirectoryName(source)!);
                File.WriteAllText(source, module.Text, UTF8);
                return Elaborate(revision, request, own, folders, relative, module.Text, roots, cost, admission, token);
            }, attempt => attempt.EndedByMachine && request.Left() > clock.Elapsed, admission, token);
            if (ended is not null)
                return ended;

            folders.Add(own);
        }

        var (export, sandbox) = ProofChallengeExportRun.Run(revision, request, folders, Path.Combine(request.Folder, EXPORT_FOLDER), Path.Combine(request.Folder, FILE), admission, token);
        cost.Add(export.Seconds, export.PeakMemory, sandbox);
        return export.Outcome switch
        {
            ProofLeanExportOutcome.Exported => cost.Exported(export),
            ProofLeanExportOutcome.Cancelled => cost.Of(ProofResultWords.CANCELLED),

            // The toolchain's own export of a challenge that elaborated, refused by the pre-check or not made whole:
            // a fault of the toolchain or of this machine, never a verdict on the challenge.
            _ => cost.Of(ProofResultWords.CRASHED, export.Reason, precheck: export.Precheck)
        };
    }

    /// <summary>The arguments <c>lean</c> elaborates one module with: the JSON messages, the options, the thread stack, the compiled module, the text.</summary>
    /// <param name="request">The challenge.</param>
    /// <param name="relative">The module's path below its folder, without an extension.</param>
    /// <returns>The arguments.</returns>
    public static IReadOnlyList<string> Arguments(ProofChallengeReplayRequest request, string relative)
    {
        ArgumentNullException.ThrowIfNull(request);

        var arguments = new List<string> { JSON };
        foreach (var option in request.Options)
        {
            arguments.Add(OPTION);
            arguments.Add($"{option.Name}={option.Value}");
        }

        if (request.ThreadStackKb is { } stack)
            arguments.Add(STACK + stack.ToString(CultureInfo.InvariantCulture));

        arguments.Add(OUTPUT);
        arguments.Add(relative + OLEAN);
        arguments.Add(relative + ".lean");
        return arguments;
    }

    /// <summary>
    /// The start of one module's elaboration: in its own folder, the only one it writes, with the revision's library and
    /// the folders of the earlier modules on its search path and, on Linux, bound read-only in the sandbox with the
    /// toolchain.
    /// </summary>
    /// <param name="revision">The revision's toolchain and library.</param>
    /// <param name="request">The challenge and its bounds.</param>
    /// <param name="own">The module's own folder.</param>
    /// <param name="earlier">The folders of the earlier modules, in their order.</param>
    /// <param name="relative">The module's path below its folder, without an extension.</param>
    /// <param name="watcher">Hears how the process goes; null: nobody.</param>
    /// <returns>The start.</returns>
    public static ProofCompiledLaunch Launch(ProofLeanSetup revision, ProofChallengeReplayRequest request, string own, IReadOnlyList<string> earlier, string relative,
        IProofProcessWatcher? watcher = null)
    {
        ArgumentNullException.ThrowIfNull(revision);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(earlier);

        var searching = revision.Searching([.. earlier]);
        return ProofCompiledLaunch.Of(request.Means, searching, new ProofProcessRequest
        {
            Program = request.Elaborator.Length > 0 ? request.Elaborator : searching.Lean,
            Arguments = [.. request.ElaboratorArguments, .. Arguments(request, relative)],
            Folder = own,
            Environment = ProofLeanEnvironment.For(searching, own, ""),
            WallCap = Positive(request.Left()),
            MemoryCap = request.MemoryCap,
            Watcher = watcher
        }, [.. revision.SearchPath, .. earlier]);
    }

    /// <summary>
    /// Whether Lean wrote a module as the file asked: a module of the module system in its parts beside the
    /// <c>.olean</c>, any other file as the <c>.olean</c> alone.
    /// </summary>
    /// <param name="folder">The module's folder.</param>
    /// <param name="relative">The module's path below it, without an extension.</param>
    /// <param name="isModuleSystem">Whether the module's text starts with <c>module</c>.</param>
    /// <returns>True when the compiled module is there in the parts its kind has.</returns>
    public static bool Written(string folder, string relative, bool isModuleSystem)
    {
        var compiled = Path.Combine(folder, relative + OLEAN);
        return File.Exists(compiled) && (!isModuleSystem || MODULE_SYSTEM_PARTS.All(part => File.Exists(Path.Combine(folder, relative + part))));
    }

    #endregion

    #region Tools

    /// <summary>One run of a module's elaboration in its own folder: no ending when it elaborated and wrote its compiled module, else how the copy ends, and whether the machine ended it.</summary>
    private static (ProofChallengeReplayResult? Ended, bool EndedByMachine) Elaborate(ProofLeanSetup revision, ProofChallengeReplayRequest request, string own, List<string> earlier, string relative,
        string text, ProofCheckRoots roots, ProofChallengeCost cost, ProofDegreeAdmission admission, CancellationToken token)
    {
        using var share = revision.EnterImport(admission, token);
        if (!share.IsAdmitted)
            return share.Outcome == ProofDegreeShareOutcome.Cancelled ? (cost.Of(ProofResultWords.CANCELLED), false) : throw ProofNodeFaults.Memory();

        var output = new ProofLeanOutput(0, roots);
        var launch = Launch(revision, request, own, earlier, relative, share);
        var process = launch.Read(ProofProcessRunner.Run(launch.Request, output, token));
        cost.Add(process.Seconds, process.PeakMemory, launch.Sandbox);

        var ended = process.Ending switch
        {
            ProofProcessEnding.NotStarted => ProofResultWords.UNSUPPORTED,
            ProofProcessEnding.Cancelled => ProofResultWords.CANCELLED,
            ProofProcessEnding.MemoryCapped => ProofResultWords.MEMORY_CAP,
            ProofProcessEnding.TimedOut => ProofResultWords.TIMEOUT,
            ProofProcessEnding.Signaled => ProofResultWords.CRASHED,
            _ when process.ExitCode is not (0 or 1) || (process.ExitCode == 1) != (output.Errors > 0) => ProofResultWords.CRASHED,
            _ when output.Unreadable > 0 || output.OverlongLines > 0 || process.OutputDropped > 0 => ProofResultWords.CRASHED,
            _ => null
        };

        if (ended is not null)
        {
            return (cost.Of(ended, ProofCheckMessages.Normalise(ended == ProofResultWords.UNSUPPORTED ? "lean could not be started: " + process.StartError : Said(process), roots)),
                process.Ending == ProofProcessEnding.Signaled || (process.Ending == ProofProcessEnding.Exited && process.ExitCode is not (0 or 1)));
        }

        // The header's import met a file of the library that could not be read: the machine's, and nothing of the challenge is in it.
        var header = ProofChallengeModules.HeaderLines(text);
        if (output.ErrorMessages.FirstOrDefault(message => message.Line <= header && ProofLeanReadFailures.IsOfTheMachine(message.Text, roots)) is { } unread)
            return (cost.Of(ProofResultWords.CRASHED, "lean could not load the library: " + unread.Text), true);

        // An error of Lean's in a module of the challenge: it does not elaborate on the revision's profile.
        if (output.Errors > 0)
            return (cost.Of(ProofResultWords.COMPLETED, ProofCheckMessages.Normalise(output.ErrorMessages.FirstOrDefault()?.Text ?? "", roots), ProofResultWords.CHALLENGE_ERROR), false);

        var isModuleSystem = ProofChallengeModules.IsModuleSystem(text);
        if (Written(own, relative, isModuleSystem))
            return (null, false);

        return (cost.Of(ProofResultWords.CRASHED, isModuleSystem && File.Exists(Path.Combine(own, relative + OLEAN))
            ? "lean wrote a module that starts with `module` without the module system's parts"
            : "lean ended without an error and wrote no compiled module"), false);
    }

    /// <summary>Makes a program's own folder empty: nothing of an earlier run is read as this one's.</summary>
    /// <param name="folder">The folder.</param>
    public static void Fresh(string folder)
    {
        if (Directory.Exists(folder))
            ProofNodeFolders.Remove(folder);

        Directory.CreateDirectory(folder);
    }

    private static string Said(ProofProcessResult process)
    {
        var how = process.Ending switch
        {
            ProofProcessEnding.Signaled => string.Create(CultureInfo.InvariantCulture, $"lean died by the signal {process.Signal}"),
            ProofProcessEnding.TimedOut => "lean passed its wall-clock cap",
            ProofProcessEnding.MemoryCapped => "lean passed its memory cap",
            ProofProcessEnding.Cancelled => "the elaboration was cancelled",
            _ => string.Create(CultureInfo.InvariantCulture, $"lean ended with {process.ExitCode} and output that does not fit it")
        };

        var tail = process.ErrorTail.Trim();
        return tail.Length == 0 ? how : $"{how}; it said: {tail}";
    }

    /// <summary>A wall-clock cap for a program: what is left of the copy's, and at least a second.</summary>
    private static TimeSpan Positive(TimeSpan left)
    {
        return left > TimeSpan.FromSeconds(1) ? left : TimeSpan.FromSeconds(1);
    }

    #endregion
}
