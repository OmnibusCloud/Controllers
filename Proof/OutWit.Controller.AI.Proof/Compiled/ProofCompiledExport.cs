using System.Diagnostics;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Statement;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// The export of a project's compiled files, as the comparator would export them, then judged without a kernel:
/// <list type="number">
/// <item>the revision's own exporter, <c>leanexport --ignore-missing &lt;solution module&gt; -- &lt;targets&gt;</c>, with
/// the revision's library and the unpacked files on its search path (the library first: no submitted file stands
/// in for one of the library's), the targets those <c>lake comparator</c> exports (the quotient when
/// <c>Quot.sound</c> is permitted, the theorems, the permitted axioms, the kernel's primitives), so that a theorem the
/// files lack makes an export without it, which the pre-check refuses, instead of a panic;</item>
/// <item>the structural pre-check of the export, against the manifest's Lean and theorems;</item>
/// <item>when it accepts, the comparator's own statement check and axiom audit, alone, against the challenge's
/// export (<see cref="ProofStatementCheckRun"/>).</item>
/// </list>
/// Each program runs under the copy's caps on its whole process tree, takes its share of the machine from the
/// admission first, as one that begins with the import of the library, and is run once more when the machine ended it
/// (<see cref="ProofLeanRetry"/>); its ending is classified (<see cref="ProofCompiledEndings"/>): a file Lean cannot load is
/// the refusal <c>load_error</c>, never a rejection. It never throws for what a program does; a machine that has not
/// the memory or the disk for one is the node's fault, and thrown.
/// </summary>
internal static class ProofCompiledExport
{
    #region Constants

    /// <summary>The export's file, in the copy's folder.</summary>
    public const string FILE = "export.ndjson";

    private const string IGNORE_MISSING = "--ignore-missing";
    private const string SEPARATOR = "--";
    private const string QUOT_SOUND = "Quot.sound";

    #endregion

    #region Functions

    /// <summary>
    /// Exports a project's compiled files and judges the export.
    /// </summary>
    /// <param name="request">What to export, where, and within what.</param>
    /// <param name="admission">The admission every program takes its share from.</param>
    /// <param name="token">Ends every program.</param>
    /// <returns>What it came to.</returns>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    /// <exception cref="Delivery.ProofPackageException">The machine has not the memory for the exporter.</exception>
    /// <exception cref="IOException">The disk is full.</exception>
    public static ProofCompiledExportResult Run(ProofCompiledExportRequest request, ProofDegreeAdmission admission, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(admission);

        var steps = new List<ProofCompiledStep>();
        var revision = request.Revision.Searching(request.Files);
        var roots = ProofCheckRoots.Of(request.Files, [.. request.Revision.SearchPath, request.Revision.Profile], request.Revision.Root, [request.Folder]);
        var path = System.IO.Path.Combine(request.Folder, FILE);
        Directory.CreateDirectory(request.Folder);

        // 1. The export, by the revision's own exporter, and once more when the machine ended it: it begins with the import of the library.
        var export = ProofLeanRetry.Run(() => Attempt(request, revision, path, roots, admission, token),
            attempt => attempt.EndedByMachine && request.Left() > TimeSpan.FromSeconds(attempt.Seconds), admission, token);
        var sandbox = export.Sandbox;
        if (export.Seconds > 0)
            steps.Add(new ProofCompiledStep(ProofCompiledWords.STEP_EXPORT, export.Seconds, export.PeakMemory));

        if (!export.IsExported)
            return Ended(export.Execution, export.Message, steps, roots, export.Refusal, sandbox);

        // 2. The pre-check, of the bytes as they were written.
        var clock = Stopwatch.StartNew();
        ProofExportCheckData precheck;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);
            precheck = ProofExportPrecheck.Check(stream, new ProofExportExpectations
            {
                Lean = request.Lean, LeanGithash = request.LeanGithash, Theorems = request.Theorems, Bytes = export.Bytes
            }, cancellation: token);
        }
        catch (OperationCanceledException)
        {
            return Ended(ProofResultWords.CANCELLED, "", steps, roots, "", sandbox);
        }

        steps.Add(new ProofCompiledStep(ProofCompiledWords.STEP_PRECHECK, clock.Elapsed.TotalSeconds, 0));
        if (!string.Equals(precheck.Sha256, export.Sha256, StringComparison.Ordinal) || precheck.Bytes != export.Bytes)
            return Ended(ProofResultWords.CRASHED, "the pre-check read other bytes than the exporter wrote", steps, roots, "", sandbox);

        if (!precheck.IsAccepted)
        {
            return new ProofCompiledExportResult
            {
                Execution = ProofResultWords.COMPLETED, Refusal = precheck.Verdict, Message = ProofCheckMessages.Normalise(precheck.Reason, roots),
                Path = path, Sha256 = export.Sha256, Bytes = export.Bytes, Precheck = precheck, Steps = steps, Sandbox = sandbox
            };
        }

        // 3. The statement check, by the comparator's own function, alone.
        var check = ProofStatementCheckRun.Run(request.Checker, new ProofStatementCheckRequest
        {
            Folder = System.IO.Path.Combine(request.Folder, "check"),
            Theorems = request.Theorems,
            Policy = request.Policy,
            Solution = path,
            SolutionBytes = export.Bytes,
            Challenge = request.Challenge,
            ChallengeBytes = request.ChallengeBytes,
            WallCap = Positive(request.Left()),
            MemoryCap = request.MemoryCap,
            Means = request.Means
        }, admission, token);
        steps.Add(new ProofCompiledStep(ProofCompiledWords.STEP_CHECK, check.Seconds, check.PeakMemory));

        return new ProofCompiledExportResult
        {
            Execution = check.Execution, Message = check.Message, Path = path, Sha256 = export.Sha256, Bytes = export.Bytes, Precheck = precheck, Check = check, Steps = steps,
            Sandbox = sandbox
        };
    }

    /// <summary>
    /// The constants an export is asked for, in the comparator's order: the quotient's four when <c>Quot.sound</c> is
    /// permitted, the theorems, the permitted axioms, the kernel's primitives.
    /// </summary>
    /// <param name="theorems">The theorems, in the manifest's order.</param>
    /// <param name="policy">The axiom policy.</param>
    /// <returns>The constants.</returns>
    public static IReadOnlyList<string> Targets(IReadOnlyList<string> theorems, ProofConfirmPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(theorems);
        ArgumentNullException.ThrowIfNull(policy);

        var targets = new List<string>();
        if (policy.Set.Contains(QUOT_SOUND))
            targets.AddRange(ProofCheckExports.QUOTIENT);

        targets.AddRange(theorems);
        targets.AddRange(policy.Ordered);
        targets.AddRange(ProofCheckExports.PRIMITIVES);
        return targets;
    }

    #endregion

    #region Tools

    /// <summary>One run of the exporter: its share of the machine, the program, and how it ended.</summary>
    private static ProofCompiledExportAttempt Attempt(ProofCompiledExportRequest request, ProofLeanSetup revision, string path, ProofCheckRoots roots, ProofDegreeAdmission admission, CancellationToken token)
    {
        using var share = admission.EnterImport(request.Share, token);
        if (!share.IsAdmitted)
            return share.Outcome == ProofDegreeShareOutcome.Cancelled ? new ProofCompiledExportAttempt { Execution = ProofResultWords.CANCELLED } : throw ProofNodeFaults.Memory();

        // A stranger's compiled files, which Lean maps and trusts: in the sandbox and the scope where the machine has them.
        using var file = new ProofProcessFile(path, ProofExportLimits.EXPORT_BYTES);
        var launch = ProofCompiledLaunch.Of(request.Means, revision, new ProofProcessRequest
        {
            Program = revision.Exporter.Length > 0 ? revision.Exporter : revision.LeanExport,
            Arguments = [.. revision.ExporterArguments, IGNORE_MISSING, request.SolutionModule, SEPARATOR, .. Targets(request.Theorems, request.Policy)],
            Folder = request.Folder,
            Environment = Environment(revision, request.Folder),
            WallCap = Positive(request.Left()),
            MemoryCap = request.MemoryCap,
            ErrorTail = ProofCompiledReplay.ERROR_TAIL,
            Watcher = share
        }, revision.SearchPath);
        var process = launch.Read(ProofProcessRunner.Run(launch.Request, file, token));
        var (execution, refusal, message) = ProofCompiledEndings.Exporter(process, roots);
        var endedByMachine = execution == ProofResultWords.CRASHED;
        if (execution == ProofResultWords.COMPLETED && refusal.Length == 0 && (file.Dropped > 0 || file.WriteFailed || file.Bytes == 0))
        {
            file.ThrowIfDiskFull();
            execution = ProofResultWords.CRASHED;
            message = file.Dropped > 0 ? $"the export is larger than {ProofExportLimits.EXPORT_BYTES} bytes" : "the export's file could not be written whole";
        }

        return new ProofCompiledExportAttempt
        {
            Execution = execution, Refusal = refusal, Message = message, Seconds = process.Seconds, PeakMemory = process.PeakMemory, Sandbox = launch.Sandbox, Bytes = file.Bytes, Sha256 = file.Sha256,
            EndedByMachine = endedByMachine
        };
    }

    /// <summary>The exporter's environment: that of a Lean process with the library and the files on its search path, and the toolchain's root.</summary>
    private static IReadOnlyDictionary<string, string> Environment(ProofLeanSetup revision, string folder)
    {
        return new Dictionary<string, string>(ProofLeanEnvironment.For(revision, folder, ""), StringComparer.Ordinal)
        {
            [ProofLeanEnvironment.LEAN_SYSROOT] = revision.Root
        };
    }

    /// <summary>A wall-clock cap for a program: what is left of the copy's, and at least a second, so that a spent cap ends the program at once.</summary>
    private static TimeSpan Positive(TimeSpan left)
    {
        return left > TimeSpan.FromSeconds(1) ? left : TimeSpan.FromSeconds(1);
    }

    private static ProofCompiledExportResult Ended(string execution, string message, List<ProofCompiledStep> steps, ProofCheckRoots roots, string refusal = "",
        string sandbox = ProofResultWords.NONE)
    {
        return new ProofCompiledExportResult { Execution = execution, Refusal = refusal, Message = ProofCheckMessages.Normalise(message, roots), Steps = steps, Sandbox = sandbox };
    }

    #endregion
}
