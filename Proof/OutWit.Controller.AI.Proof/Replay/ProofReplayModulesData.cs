using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What one copy of <c>Proof.ReplayModules</c> returns: each module's replay (as a blob of rows), and the
/// aggregate: how many were replayed and what they came to, how the copy ended, and what it cost. Nothing names
/// the machine or its platform.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofReplayModulesData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayModulesData other)
            return false;

        return Ticket.Is(other.Ticket)
               && FaultCode.Is(other.FaultCode)
               && FaultMessage.Is(other.FaultMessage)
               && Execution.Is(other.Execution)
               && Outcome.Is(other.Outcome)
               && Refusal.Is(other.Refusal)
               && Modules.Is(other.Modules)
               && Accepted.Is(other.Accepted)
               && Rejected.Is(other.Rejected)
               && LoadErrors.Is(other.LoadErrors)
               && NotCompleted.Is(other.NotCompleted)
               && RowsBlobId.Is(other.RowsBlobId)
               && RowsSha256.Is(other.RowsSha256)
               && RowsBytes.Is(other.RowsBytes)
               && Steps.Is(other.Steps)
               && Seconds.Is(other.Seconds, tolerance)
               && PeakBytes.Is(other.PeakBytes)
               && Caps.Check(other.Caps)
               && Message.Is(other.Message)
               && Sandbox.Is(other.Sandbox);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayModulesData Clone()
    {
        return new ProofReplayModulesData
        {
            Ticket = Ticket,
            FaultCode = FaultCode,
            FaultMessage = FaultMessage,
            Execution = Execution,
            Outcome = Outcome,
            Refusal = Refusal,
            Modules = Modules,
            Accepted = Accepted,
            Rejected = Rejected,
            LoadErrors = LoadErrors,
            NotCompleted = NotCompleted,
            RowsBlobId = RowsBlobId,
            RowsSha256 = RowsSha256,
            RowsBytes = RowsBytes,
            Steps = [.. Steps.Select(item => item.Clone())],
            Seconds = Seconds,
            PeakBytes = PeakBytes,
            Caps = Caps?.Clone(),
            Message = Message,
            Sandbox = Sandbox
        };
    }

    #endregion

    #region Properties

    /// <summary>The ticket of the package the result answers. Never written to a document.</summary>
    [MemoryPackOrder(0)]
    public string Ticket { get; set; } = "";

    /// <summary>Empty when the node worked on the package; else why it could not, one of the node faults.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string FaultCode { get; set; } = "";

    /// <summary>The sentence that goes with the fault, in fixed words.</summary>
    [MemoryPackOrder(2)]
    public string FaultMessage { get; set; } = "";

    /// <summary>How the copy ended: <c>completed</c> when every module's process ended by itself.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Execution { get; set; } = "";

    /// <summary><c>accepted</c> when every module was, <c>kernel_rejected</c> when the kernel rejected one, <c>undetermined</c> otherwise.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Outcome { get; set; } = "";

    /// <summary><c>load_error</c> when Lean could not load a compiled file, an archive's refusal, or empty.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Refusal { get; set; } = "";

    /// <summary>The modules of the batch.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public int Modules { get; set; }

    /// <summary>Those the kernel accepted.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public int Accepted { get; set; }

    /// <summary>Those the kernel rejected.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public int Rejected { get; set; }

    /// <summary>Those whose files Lean could not load.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public int LoadErrors { get; set; }

    /// <summary>Those whose process did not end by itself (a cap, a crash, a cancel), or never ran.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public int NotCompleted { get; set; }

    /// <summary>The blob with every module's row, in the batch's order; empty when there is none.</summary>
    [MemoryPackOrder(11)]
    public Guid RowsBlobId { get; set; }

    /// <summary>SHA-256 of that blob's bytes.</summary>
    [MemoryPackOrder(12)]
    public string RowsSha256 { get; set; } = "";

    /// <summary>Size of that blob in bytes.</summary>
    [MemoryPackOrder(13)]
    public long RowsBytes { get; set; }

    /// <summary>What each step cost, in order: the unpacking, the replay.</summary>
    [MemoryPackOrder(14)]
    public List<ProofCompiledStepData> Steps { get; set; } = [];

    /// <summary>The copy's wall-clock seconds; null when nothing ran.</summary>
    [ToString]
    [MemoryPackOrder(15)]
    public double? Seconds { get; set; }

    /// <summary>The largest peak of any module's process tree; null when none was measured.</summary>
    [ToString]
    [MemoryPackOrder(16)]
    public long? PeakBytes { get; set; }

    /// <summary>The caps the copy ran under.</summary>
    [MemoryPackOrder(17)]
    public ProofCapsData? Caps { get; set; }

    /// <summary>Why the package was refused (with <see cref="Refusal"/>), normalised; empty otherwise.</summary>
    [ToString]
    [MemoryPackOrder(18)]
    public string Message { get; set; } = "";

    /// <summary>The sandbox the copy's programs ran in: <c>bwrap</c> or <c>none</c>; empty when none started.</summary>
    [ToString]
    [MemoryPackOrder(19)]
    public string Sandbox { get; set; } = "";

    #endregion
}
