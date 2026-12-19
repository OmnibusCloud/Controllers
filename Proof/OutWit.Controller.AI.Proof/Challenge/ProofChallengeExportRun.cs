using System.Globalization;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// The export of a <c>replay</c> challenge's last module by the revision's own exporter, as the compiled form's programs
/// run: <c>leanexport &lt;module&gt; -- &lt;targets&gt;</c> in a folder of its own, with the revision's library and the
/// challenge's modules on its search path; on Linux in our bubblewrap inside the user's systemd scope where the machine
/// has them (<see cref="ProofCompiledLaunch"/>), bound read-only to the toolchain, the library and the modules' folders,
/// writable only in its own; elsewhere under the process runner's caps. Its standard output is written into a file by
/// this process, byte for byte with its SHA-256 on the way and within a bound, and held to the structural pre-check. It
/// never throws for what the exporter does.
/// </summary>
internal static class ProofChallengeExportRun
{
    #region Constants

    private const string SEPARATOR = "--";

    #endregion

    #region Functions

    /// <summary>
    /// Exports the challenge's last module.
    /// </summary>
    /// <param name="revision">The revision's toolchain and library.</param>
    /// <param name="request">The challenge and its bounds.</param>
    /// <param name="modules">The folders of the challenge's modules, in their order.</param>
    /// <param name="folder">The exporter's own folder.</param>
    /// <param name="path">The file the export is written to.</param>
    /// <param name="admission">The admission the exporter takes its share from.</param>
    /// <param name="token">Ends the exporter.</param>
    /// <returns>The export, or why there is none; and the sandbox it ran in.</returns>
    public static (ProofLeanExportResult Export, string Sandbox) Run(ProofLeanSetup revision, ProofChallengeReplayRequest request, IReadOnlyList<string> modules, string folder,
        string path, ProofDegreeAdmission admission, CancellationToken token)
    {
        var roots = ProofCheckRoots.For(revision, request.Folder, request.Folder);

        // The folder is on the exporter's search path: nothing of an earlier run is read as this one's.
        ProofChallengeReplay.Fresh(folder);

        using var share = admission.Enter(token);
        if (!share.IsAdmitted)
        {
            return share.Outcome == ProofDegreeShareOutcome.Cancelled
                ? (new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Cancelled }, ProofResultWords.NONE)
                : (Failed(roots, "the machine cannot hold the exporter: " + share.Reason), ProofResultWords.NONE);
        }

        using var file = new ProofProcessFile(path, ProofExportLimits.EXPORT_BYTES);
        var launch = Launch(revision, request, modules, folder);
        var process = launch.Read(ProofProcessRunner.Run(launch.Request, file, token));

        var failure = Failure(process, file);
        if (failure != null)
        {
            ProofNodeFolders.RemoveFile(path);
            return process.Ending == ProofProcessEnding.Cancelled
                ? (new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Cancelled, Seconds = process.Seconds, PeakMemory = process.PeakMemory }, launch.Sandbox)
                : (Failed(roots, failure + Said(process.ErrorTail), process.Seconds, process.PeakMemory), launch.Sandbox);
        }

        ProofExportCheckData precheck;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);
            precheck = ProofExportPrecheck.Check(stream, new ProofExportExpectations { Lean = request.Lean, LeanGithash = request.LeanGithash, Theorems = request.Theorems, Bytes = file.Bytes },
                cancellation: token);
        }
        catch (OperationCanceledException)
        {
            return (new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Cancelled, Seconds = process.Seconds, PeakMemory = process.PeakMemory }, launch.Sandbox);
        }

        var accepted = precheck.IsAccepted && string.Equals(precheck.Sha256, file.Sha256, StringComparison.Ordinal) && precheck.Bytes == file.Bytes;
        return (new ProofLeanExportResult
        {
            Outcome = accepted ? ProofLeanExportOutcome.Exported : ProofLeanExportOutcome.Refused,
            Reason = accepted ? "" : ProofCheckMessages.Normalise(Refusal(precheck, file), roots),
            Path = path,
            Sha256 = file.Sha256,
            Bytes = file.Bytes,
            Precheck = precheck,
            Seconds = process.Seconds,
            PeakMemory = process.PeakMemory
        }, launch.Sandbox);
    }

    /// <summary>
    /// The start of the exporter: in its own folder, the only one it writes, with the revision's library and the
    /// challenge's modules on its search path and, on Linux, bound read-only in the sandbox with the toolchain.
    /// </summary>
    /// <param name="revision">The revision's toolchain and library.</param>
    /// <param name="request">The challenge and its bounds.</param>
    /// <param name="modules">The folders of the challenge's modules, in their order.</param>
    /// <param name="folder">The exporter's own folder.</param>
    /// <returns>The start.</returns>
    public static ProofCompiledLaunch Launch(ProofLeanSetup revision, ProofChallengeReplayRequest request, IReadOnlyList<string> modules, string folder)
    {
        ArgumentNullException.ThrowIfNull(revision);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(modules);

        var searching = revision.Searching([.. modules]);
        return ProofCompiledLaunch.Of(request.Means, searching, new ProofProcessRequest
        {
            Program = searching.Exporter.Length > 0 ? searching.Exporter : searching.LeanExport,
            Arguments = [.. searching.ExporterArguments, request.Modules[^1].Name, SEPARATOR, .. ProofCompiledExport.Targets(request.Theorems, request.Policy)],
            Folder = folder,
            Environment = ProofLeanEnvironment.ForExport(searching, folder),
            WallCap = Positive(request.Left()),
            MemoryCap = request.MemoryCap
        }, [.. revision.SearchPath, .. modules]);
    }

    #endregion

    #region Tools

    /// <summary>Why a run of the exporter gave no export whole; null when it did.</summary>
    private static string? Failure(ProofProcessResult process, ProofProcessFile file)
    {
        return process.Ending switch
        {
            ProofProcessEnding.NotStarted => "the exporter could not be started: " + process.StartError,
            ProofProcessEnding.Cancelled => "the export was cancelled",
            ProofProcessEnding.TimedOut => "the exporter passed its wall-clock cap",
            ProofProcessEnding.MemoryCapped => "the exporter passed its memory cap",
            ProofProcessEnding.Signaled => string.Create(CultureInfo.InvariantCulture, $"the exporter died by the signal {process.Signal}"),
            _ when process.ExitCode != 0 => string.Create(CultureInfo.InvariantCulture, $"the exporter ended with {process.ExitCode}"),
            _ when file.Dropped > 0 => string.Create(CultureInfo.InvariantCulture, $"the export is larger than {ProofExportLimits.EXPORT_BYTES} bytes"),
            _ when file.WriteFailed => "the export's file could not be written",
            _ when file.Bytes == 0 => "the exporter wrote nothing",
            _ => null
        };
    }

    private static string Refusal(ProofExportCheckData precheck, ProofProcessFile file)
    {
        if (!precheck.IsAccepted)
            return string.Create(CultureInfo.InvariantCulture, $"the pre-check refused the export: {precheck.Verdict} at line {precheck.Line}: {precheck.Reason}");

        return string.Create(CultureInfo.InvariantCulture, $"the pre-check read {precheck.Bytes} bytes of SHA-256 {precheck.Sha256}, the exporter wrote {file.Bytes} of {file.Sha256}");
    }

    private static string Said(string tail)
    {
        var text = tail.Trim();
        return text.Length == 0 ? "" : "; it said: " + text;
    }

    private static ProofLeanExportResult Failed(ProofCheckRoots roots, string reason, double seconds = 0, long peak = 0)
    {
        return new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Failed, Reason = ProofCheckMessages.Normalise(reason, roots), Seconds = seconds, PeakMemory = peak };
    }

    /// <summary>A wall-clock cap for a program: what is left of the copy's, and at least a second.</summary>
    private static TimeSpan Positive(TimeSpan left)
    {
        return left > TimeSpan.FromSeconds(1) ? left : TimeSpan.FromSeconds(1);
    }

    #endregion
}
