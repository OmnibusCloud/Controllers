using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// The export of a <c>replay</c> challenge on the revision's profile, as a reader makes it again from the certificate:
/// each module written under its name (<c>A/B/C.lean</c> below the folder) and elaborated in order by the revision's own
/// <c>lean</c> with the challenge's options and thread stack, writing its compiled module beside it, the folder on the
/// search path after the revision's library; then the revision's exporter on the last module with the names the
/// comparator exports (the quotient when <c>Quot.sound</c> is permitted, the theorems, the permitted axioms, the
/// kernel's primitives), and the export held to the structural pre-check. A module that gives an error does not
/// elaborate on the profile: a <c>challenge_error</c> with Lean's first error, normalised, and no export. Each process
/// takes its share of the machine from the admission and runs under the copy's caps; nothing here throws for what a
/// program does.
/// </summary>
internal static class ProofChallengeReplay
{
    #region Constants

    /// <summary>The export's file, in the folder.</summary>
    public const string FILE = "challenge.ndjson";

    private const string JSON = "--json";
    private const string OUTPUT = "-o";
    private const string OPTION = "-D";
    private const string STACK = "--tstack=";

    /// <summary>The most bytes of a challenge's export: the ceiling of any export.</summary>
    private const long MAX_EXPORT_BYTES = Model.Export.ProofExportLimits.EXPORT_BYTES;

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
    /// <exception cref="IOException">A module's text could not be written to the folder.</exception>
    public static ProofChallengeReplayResult Run(ProofLeanSetup revision, ProofChallengeReplayRequest request, ProofDegreeAdmission admission, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(revision);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(admission);

        Directory.CreateDirectory(request.Folder);
        var searching = revision.Searching(request.Folder);
        var roots = ProofCheckRoots.For(revision, request.Folder, request.Folder);
        var seconds = 0.0;
        long peak = 0;

        foreach (var module in request.Modules)
        {
            var relative = ProofChallengeModules.RelativePath(module.Name);
            var source = Path.Combine(request.Folder, relative + ".lean");
            Directory.CreateDirectory(Path.GetDirectoryName(source)!);
            File.WriteAllText(source, module.Text, UTF8);

            var (ended, process) = Elaborate(searching, request, relative, roots, admission, token);
            seconds += process?.Seconds ?? 0;
            peak = Math.Max(peak, process?.PeakMemory ?? 0);
            if (ended is not null)
                return Costed(ended, seconds, peak);
        }

        var export = ProofLeanExport.Run(revision, new ProofLeanExportRequest
        {
            Folder = request.Folder,
            Module = request.Modules[^1].Name,
            Targets = ProofCompiledExport.Targets(request.Theorems, request.Policy),
            Theorem = request.Theorems[0],
            Theorems = request.Theorems,
            Lean = request.Lean,
            LeanGithash = request.LeanGithash,
            File = FILE,
            Cap = MAX_EXPORT_BYTES,
            WallCap = Positive(request.Left()),
            MemoryCap = request.MemoryCap
        }, admission, token);

        seconds += export.Seconds;
        peak = Math.Max(peak, export.PeakMemory);
        return export.Outcome switch
        {
            ProofLeanExportOutcome.Exported => new ProofChallengeReplayResult
            {
                Execution = ProofResultWords.COMPLETED, Path = export.Path, Sha256 = export.Sha256, Bytes = export.Bytes, Precheck = export.Precheck, Seconds = seconds, PeakMemory = peak
            },
            ProofLeanExportOutcome.Cancelled => new ProofChallengeReplayResult { Execution = ProofResultWords.CANCELLED, Seconds = seconds, PeakMemory = peak },

            // The toolchain's own export of a challenge that elaborated, refused by the pre-check or not made whole:
            // a fault of the toolchain or of this machine, never a verdict on the challenge.
            _ => new ProofChallengeReplayResult { Execution = ProofResultWords.CRASHED, Message = export.Reason, Precheck = export.Precheck, Seconds = seconds, PeakMemory = peak }
        };
    }

    /// <summary>The arguments <c>lean</c> elaborates one module with: the JSON messages, the options, the thread stack, the compiled module, the text.</summary>
    /// <param name="request">The challenge.</param>
    /// <param name="relative">The module's path below the folder, without an extension.</param>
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
        arguments.Add(relative + ".olean");
        arguments.Add(relative + ".lean");
        return arguments;
    }

    #endregion

    #region Tools

    /// <summary>One module's elaboration: null when it elaborated and wrote its compiled module, else how the copy ends.</summary>
    private static (ProofChallengeReplayResult? Ended, ProofProcessResult? Process) Elaborate(ProofLeanSetup searching, ProofChallengeReplayRequest request, string relative,
        ProofCheckRoots roots, ProofDegreeAdmission admission, CancellationToken token)
    {
        var compiled = Path.Combine(request.Folder, relative + ".olean");
        File.Delete(compiled);

        using var share = admission.Enter(token);
        if (!share.IsAdmitted)
        {
            var execution = share.Outcome == ProofDegreeShareOutcome.Cancelled ? ProofResultWords.CANCELLED : ProofResultWords.UNSUPPORTED;
            return (new ProofChallengeReplayResult { Execution = execution, Message = ProofCheckMessages.Normalise(share.Reason, roots) }, null);
        }

        var output = new ProofLeanOutput(0, roots);
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = searching.Lean,
            Arguments = Arguments(request, relative),
            Folder = request.Folder,
            Environment = ProofLeanEnvironment.For(searching, request.Folder, ""),
            WallCap = Positive(request.Left()),
            MemoryCap = request.MemoryCap
        }, output, token);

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
            var why = ended == ProofResultWords.UNSUPPORTED ? "lean could not be started: " + process.StartError : Said(process);
            return (new ProofChallengeReplayResult { Execution = ended, Message = ProofCheckMessages.Normalise(why, roots) }, process);
        }

        // An error of Lean's in a module of the challenge: it does not elaborate on the revision's profile.
        if (output.Errors > 0)
        {
            var first = output.ErrorMessages.FirstOrDefault()?.Text ?? "";
            return (new ProofChallengeReplayResult { Execution = ProofResultWords.COMPLETED, Refusal = ProofResultWords.CHALLENGE_ERROR, Message = ProofCheckMessages.Normalise(first, roots) },
                process);
        }

        return File.Exists(compiled)
            ? (null, process)
            : (new ProofChallengeReplayResult { Execution = ProofResultWords.CRASHED, Message = "lean ended without an error and wrote no compiled module" }, process);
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

    private static ProofChallengeReplayResult Costed(ProofChallengeReplayResult result, double seconds, long peak)
    {
        return new ProofChallengeReplayResult
        {
            Execution = result.Execution, Refusal = result.Refusal, Message = result.Message, Precheck = result.Precheck, Seconds = seconds, PeakMemory = peak
        };
    }

    /// <summary>A wall-clock cap for a program: what is left of the copy's, and at least a second.</summary>
    private static TimeSpan Positive(TimeSpan left)
    {
        return left > TimeSpan.FromSeconds(1) ? left : TimeSpan.FromSeconds(1);
    }

    #endregion
}
