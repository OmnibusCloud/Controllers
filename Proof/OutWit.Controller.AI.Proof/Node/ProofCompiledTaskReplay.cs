using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// <c>Proof.ReplayModules</c> on a node: the package's batch of the manifest's modules replayed by Lean's kernel, one
/// <c>leanchecker</c> process a module, each exactly once (<see cref="ProofCompiledReplay"/>), as many at once as the
/// machine's admission gives room for. Every module's row goes back as a blob, beside the aggregate: the batch is
/// accepted only when every module is.
/// </summary>
internal sealed class ProofCompiledTaskReplay : ProofCompiledTask<ProofReplayModulesData>
{
    #region Constants

    /// <summary>The step of the replay, as the answer's steps name it.</summary>
    public const string STEP_REPLAY = "replay";

    /// <summary>Which execution of a module that did not complete speaks for the batch, the first found in this order.</summary>
    private static readonly string[] PRECEDENCE =
        [ProofResultWords.CANCELLED, ProofResultWords.MEMORY_CAP, ProofResultWords.TIMEOUT, ProofResultWords.CRASHED, ProofResultWords.UNSUPPORTED];

    #endregion

    #region Constructors

    /// <summary>Makes the task.</summary>
    /// <param name="node">The node.</param>
    /// <param name="blobs">The host's blobs.</param>
    /// <param name="logger">The node's log.</param>
    public ProofCompiledTaskReplay(ProofNode node, IWitBlobService blobs, ILogger logger)
        : base(node, blobs, logger)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override ProofReplayModulesData Work(ProofCompiledRun run, CancellationToken token)
    {
        var package = run.Package;
        var batch = package.Batch.Select(index => run.Inputs.Modules[index].Module).ToList();
        var clock = Stopwatch.StartNew();
        var replays = ProofCompiledReplay.Run(new ProofCompiledReplayRequest
        {
            Revision = run.Revision,
            Files = run.Files,
            Modules = batch,
            Folder = Path.Combine(run.Folder, "replay"),
            MemoryCap = run.MemoryCap,
            WallCap = run.Left(),
            Places = Math.Clamp(Node.Admission.Places(), 1, batch.Count),
            Means = run.Means
        }, Node.Admission, token);
        token.ThrowIfCancellationRequested();
        run.Steps.Add(new ProofCompiledStepData { Step = STEP_REPLAY, Seconds = clock.Elapsed.TotalSeconds, PeakBytes = replays.Max(replay => replay.PeakMemory ?? 0) });
        foreach (var _ in replays)
            run.Progress?.Checked();

        var rows = replays.Select((replay, place) => new ProofModuleRowData
        {
            Index = package.Batch[place],
            Module = replay.Module,
            Execution = replay.Execution,
            Outcome = replay.Outcome,
            Refusal = replay.Refusal,
            Message = ProofCheckMessages.Cut(replay.Message),
            ExitCode = replay.ExitCode,
            Signal = replay.Signal,
            Seconds = replay.Seconds,
            PeakBytes = replay.PeakMemory
        }).ToList();
        var path = Path.Combine(run.Folder, "modules.bin");
        ProofPackageWriter.Write(path, ProofPackageKind.ModuleRows, rows);
        var sha256 = ProofPackageCodec.HashFile(path);
        var blobId = ProofPackageTransfer.UploadAsync(Blobs, path, $"{rows.Count} module rows", Logger, token, Node.Retries).GetAwaiter().GetResult();

        var answer = Aggregate(package, run.Steps, rows);
        answer.Sandbox = replays.Select(replay => replay.Sandbox).FirstOrDefault(word => word.Length > 0) ?? "";
        answer.RowsBlobId = blobId;
        answer.RowsSha256 = sha256;
        answer.RowsBytes = new FileInfo(path).Length;
        Logger.LogInformation("Proof: {Modules} modules replayed in {Seconds:F1} s: {Accepted} accepted, {Rejected} rejected, {Load} not loaded, {Left} not completed",
            rows.Count, clock.Elapsed.TotalSeconds, answer.Accepted, answer.Rejected, answer.LoadErrors, answer.NotCompleted);
        return answer;
    }

    /// <inheritdoc />
    protected override ProofReplayModulesData Refused(ProofCompiledRun run, ProofCompiledRefusal refusal)
    {
        return new ProofReplayModulesData
        {
            Ticket = run.Package.Ticket,
            Execution = ProofResultWords.COMPLETED,
            Outcome = ProofResultWords.UNDETERMINED,
            Refusal = refusal.Code,
            Message = ProofCheckMessages.Cut(refusal.Message),
            Modules = run.Package.Batch.Count,
            Steps = run.Steps,
            Seconds = run.Steps.Sum(step => step.Seconds),
            Caps = run.Package.Caps?.Clone()
        };
    }

    /// <inheritdoc />
    protected override ProofReplayModulesData Fault(ProofCompiledPackageData package, ProofPackageException refused)
    {
        return new ProofReplayModulesData
        {
            Ticket = ProofTickets.IsWellFormed(package.Ticket) ? package.Ticket : "",
            FaultCode = refused.Code,
            FaultMessage = ProofCheckMessages.Cut(refused.Message)
        };
    }

    /// <summary>
    /// What a batch came to: <c>completed</c> when every module's process ended by itself, else the execution of a
    /// module that did not, by <see cref="PRECEDENCE"/>; <c>kernel_rejected</c> when the kernel rejected a module,
    /// <c>accepted</c> when it accepted every one, <c>undetermined</c> otherwise; <c>load_error</c> when Lean could not
    /// load a module's files. The message of a batch that did not complete names its first module that did not, and how:
    /// two copies ended alike only when the same module ended alike in both.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="steps">What its steps took.</param>
    /// <param name="rows">Every module's row.</param>
    /// <returns>The answer, without its blob.</returns>
    internal static ProofReplayModulesData Aggregate(ProofCompiledPackageData package, List<ProofCompiledStepData> steps, IReadOnlyList<ProofModuleRowData> rows)
    {
        var completed = rows.Count(row => row.Execution == ProofResultWords.COMPLETED);
        var rejected = rows.Count(row => row.Outcome == ProofResultWords.KERNEL_REJECTED);
        var accepted = rows.Count(row => row.Outcome == ProofResultWords.ACCEPTED);
        var loads = rows.Count(row => row.Refusal == ProofCompiledEndings.LOAD_ERROR);
        var execution = completed == rows.Count
            ? ProofResultWords.COMPLETED
            : PRECEDENCE.FirstOrDefault(word => rows.Any(row => row.Execution == word)) ?? ProofResultWords.CRASHED;
        var outcome = rejected > 0 ? ProofResultWords.KERNEL_REJECTED : accepted == rows.Count ? ProofResultWords.ACCEPTED : ProofResultWords.UNDETERMINED;
        return new ProofReplayModulesData
        {
            Ticket = package.Ticket,
            Execution = execution,
            Outcome = outcome,
            Refusal = loads > 0 ? ProofCompiledEndings.LOAD_ERROR : "",
            Message = rows.Where(row => row.Execution != ProofResultWords.COMPLETED).MinBy(row => row.Index) is { } first ? ProofCheckMessages.Cut(Said(first)) : "",
            Modules = rows.Count,
            Accepted = accepted,
            Rejected = rejected,
            LoadErrors = loads,
            NotCompleted = rows.Count - completed,
            Steps = steps,
            Seconds = steps.Sum(step => step.Seconds),
            PeakBytes = rows.Max(row => row.PeakBytes),
            Caps = package.Caps?.Clone()
        };
    }

    private static string Said(ProofModuleRowData row)
    {
        return $"{row.Module}: {row.Execution}" + (row.Message.Length > 0 ? ": " + row.Message : "");
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override string Verification => ProofResultWords.FAST;

    #endregion
}
