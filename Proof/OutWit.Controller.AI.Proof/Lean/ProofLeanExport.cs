using System.Globalization;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// An export by the toolchain's own exporter (<c>leanexport</c>, which the official release
/// carries): <c>leanexport &lt;module&gt; -- &lt;constants&gt;</c> imports the compiled module with the
/// profile behind it, and writes the constants and everything they rest on, down to the axioms,
/// as NDJSON on its standard output. The output is written into a file byte for byte with its
/// SHA-256 on the way, within a bound, and the export is then read by the structural pre-check of
/// the model package (<see cref="ProofExportPrecheck"/>): an export the toolchain made must pass
/// it, and a refusal is a defect of the controller's or the toolchain's, never a verdict on the
/// item. The exporter runs under the request's caps on its whole process tree, with a cleared
/// environment, and takes its share of the machine from the admission before it starts: it
/// imports the profile as a checking process does. An exporter that ended on its own with an exit
/// other than 0, or by a signal, is run once more (<see cref="ProofLeanRetry"/>): on a machine short
/// of memory it cannot read a compiled file of the profile, and ends so at once.
/// </summary>
internal static class ProofLeanExport
{
    #region Constants

    private const string SEPARATOR = "--";

    #endregion

    #region Functions

    /// <summary>
    /// Exports from a compiled module.
    /// </summary>
    /// <param name="setup">The toolchain and the profile's search path.</param>
    /// <param name="request">The module, the constants, the bounds.</param>
    /// <param name="admission">The admission the exporter takes its share from; null: <see cref="ProofDegreeAdmission.Shared"/>.</param>
    /// <param name="token">Cancels the export, also while it waits for its share.</param>
    /// <returns>The export with its digest, size and pre-check, or why there is none.</returns>
    /// <exception cref="ArgumentNullException">The setup or the request is null.</exception>
    /// <exception cref="IOException">The disk is full: no answer about the export.</exception>
    public static ProofLeanExportResult Run(ProofLeanSetup setup, ProofLeanExportRequest request, ProofDegreeAdmission? admission = null, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(request);

        var gate = admission ?? ProofDegreeAdmission.Shared;
        return ProofLeanRetry.Run(() => Attempt(setup, request, gate, token), attempt => attempt.EndedByMachine, gate, token).Result;
    }

    #endregion

    #region Tools

    /// <summary>One run of the exporter, and whether the machine ended it: an exit other than 0, or a signal (<see cref="ProofLeanRetry"/>).</summary>
    private static (ProofLeanExportResult Result, bool EndedByMachine) Attempt(ProofLeanSetup setup, ProofLeanExportRequest request, ProofDegreeAdmission admission, CancellationToken token)
    {
        var roots = ProofCheckRoots.For(setup, request.Folder, request.Folder);
        if (token.IsCancellationRequested)
            return (new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Cancelled }, false);

        // A module's compiled file lies at its name's parts as folders, as Lean finds it.
        if (!File.Exists(Path.Combine(request.Folder, request.Module.Replace('.', Path.DirectorySeparatorChar) + ".olean")))
            return (Failed(roots, $"there is no compiled module {request.Module} to export from"), false);

        using var share = request.Share > 0 ? admission.Enter(request.Share, token) : setup.EnterImport(admission, token);
        if (!share.IsAdmitted)
        {
            return (share.Outcome switch
            {
                ProofDegreeShareOutcome.Cancelled => new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Cancelled },
                ProofDegreeShareOutcome.GivenUp => Failed(roots, "the exporter was not started: " + share.Reason),
                _ => Failed(roots, "the machine cannot hold the exporter: " + share.Reason)
            }, false);
        }

        var path = Path.Combine(request.Folder, request.File);
        using var file = new ProofProcessFile(path, request.Cap);
        var process = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = setup.Exporter.Length > 0 ? setup.Exporter : setup.LeanExport,
            Arguments = [.. setup.ExporterArguments, request.Module, SEPARATOR, .. request.Targets],
            Folder = request.Folder,
            Environment = ProofLeanEnvironment.ForExport(setup, request.Folder),
            WallCap = request.WallCap,
            MemoryCap = request.MemoryCap,
            Watcher = share
        }, file, token);

        var cost = (Seconds: process.Seconds, Peak: process.PeakMemory);
        var failure = Failure(process, file, request.Cap);
        if (failure != null)
        {
            TryDelete(path);
            file.ThrowIfDiskFull();
            var endedByMachine = process.Ending == ProofProcessEnding.Signaled || (process.Ending == ProofProcessEnding.Exited && process.ExitCode != 0);
            return (process.Ending == ProofProcessEnding.Cancelled
                ? new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Cancelled, Seconds = cost.Seconds, PeakMemory = cost.Peak }
                : Failed(roots, failure + Said(process.ErrorTail), cost), endedByMachine);
        }

        var precheck = Precheck(path, request, file.Bytes, token);
        if (precheck == null)
            return (new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Cancelled, Seconds = cost.Seconds, PeakMemory = cost.Peak }, false);

        var accepted = precheck.IsAccepted && string.Equals(precheck.Sha256, file.Sha256, StringComparison.Ordinal) && precheck.Bytes == file.Bytes;
        return (new ProofLeanExportResult
        {
            Outcome = accepted ? ProofLeanExportOutcome.Exported : ProofLeanExportOutcome.Refused,
            Reason = accepted ? "" : ProofCheckMessages.Normalise(Refusal(precheck, file), roots),
            Path = path,
            Sha256 = file.Sha256,
            Bytes = file.Bytes,
            Precheck = precheck,
            Seconds = cost.Seconds,
            PeakMemory = cost.Peak
        }, false);
    }

    /// <summary>Why a run of the exporter gave no export whole; null when it did.</summary>
    private static string? Failure(ProofProcessResult process, ProofProcessFile file, long cap)
    {
        return process.Ending switch
        {
            ProofProcessEnding.NotStarted => "the exporter could not be started: " + process.StartError,
            ProofProcessEnding.Cancelled => "the export was cancelled",
            ProofProcessEnding.TimedOut => "the exporter passed its wall-clock cap",
            ProofProcessEnding.MemoryCapped => "the exporter passed its memory cap",
            ProofProcessEnding.Signaled => string.Create(CultureInfo.InvariantCulture, $"the exporter died by the signal {process.Signal}"),
            _ when process.ExitCode != 0 => string.Create(CultureInfo.InvariantCulture, $"the exporter ended with {process.ExitCode}"),
            _ when file.Dropped > 0 => string.Create(CultureInfo.InvariantCulture, $"the export is larger than {cap} bytes"),
            _ when file.WriteFailed => "the export's file could not be written",
            _ when file.Bytes == 0 => "the exporter wrote nothing",
            _ => null
        };
    }

    /// <summary>The pre-check of the written export; null when it was cancelled.</summary>
    private static ProofExportCheckData? Precheck(string path, ProofLeanExportRequest request, long bytes, CancellationToken token)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
            var theorems = request.Theorems.Count > 0 ? request.Theorems : [request.Theorem];
            return ProofExportPrecheck.Check(stream, new ProofExportExpectations { Lean = request.Lean, LeanGithash = request.LeanGithash, Theorems = theorems, Bytes = bytes },
                cancellation: token);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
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

    private static ProofLeanExportResult Failed(ProofCheckRoots roots, string reason, (double Seconds, long Peak) cost = default)
    {
        return new ProofLeanExportResult
        {
            Outcome = ProofLeanExportOutcome.Failed,
            Reason = ProofCheckMessages.Normalise(reason, roots),
            Seconds = cost.Seconds,
            PeakMemory = cost.Peak
        };
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    #endregion
}
