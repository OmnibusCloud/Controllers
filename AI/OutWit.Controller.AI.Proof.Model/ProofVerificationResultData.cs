using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// What one copy of a full- or fast-stage verification returns, small and inline: which verification
/// and ticket, the node's pre-check, the digests it read, the ending, the execution and the outcome it
/// classified, the theorems' axioms as audited, the modules replayed, the time and the tree's peak, the
/// caps and the sandbox. Nothing names the machine or its platform.
/// <para>
/// When the node could not work on the package at all, <see cref="FaultCode"/> says why: no copy ran,
/// and the work goes elsewhere.
/// </para>
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofVerificationResultData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofVerificationResultData other)
            return false;

        return Verification.Is(other.Verification)
               && Ticket.Is(other.Ticket)
               && FaultCode.Is(other.FaultCode)
               && FaultMessage.Is(other.FaultMessage)
               && Precheck.Check(other.Precheck)
               && ExportSha256.Is(other.ExportSha256)
               && ChallengeExportSha256.Is(other.ChallengeExportSha256)
               && Refusal.Is(other.Refusal)
               && Ending.Check(other.Ending)
               && Execution.Is(other.Execution)
               && Outcome.Is(other.Outcome)
               && Theorems.Is(other.Theorems)
               && Modules.Is(other.Modules)
               && Seconds.Is(other.Seconds, tolerance)
               && PeakBytes.Is(other.PeakBytes)
               && Caps.Check(other.Caps)
               && Sandbox.Is(other.Sandbox);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofVerificationResultData Clone()
    {
        return new ProofVerificationResultData
        {
            Verification = Verification,
            Ticket = Ticket,
            FaultCode = FaultCode,
            FaultMessage = FaultMessage,
            Precheck = Precheck?.Clone(),
            ExportSha256 = ExportSha256,
            ChallengeExportSha256 = ChallengeExportSha256,
            Refusal = Refusal,
            Ending = Ending?.Clone(),
            Execution = Execution,
            Outcome = Outcome,
            Theorems = [.. Theorems.Select(item => item.Clone())],
            Modules = Modules,
            Seconds = Seconds,
            PeakBytes = PeakBytes,
            Caps = Caps?.Clone(),
            Sandbox = Sandbox
        };
    }

    #endregion

    #region Properties

    /// <summary>
    /// <c>compare</c>, <c>kernel</c>, <c>fast</c>, <c>challenge_export</c>, <c>export_compiled</c> or
    /// <c>profile</c>.
    /// </summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Verification { get; set; } = "";

    /// <summary>The ticket of the package the result answers. Never written to a document.</summary>
    [MemoryPackOrder(1)]
    public string Ticket { get; set; } = "";

    /// <summary>Empty when the node worked on the package; else why it could not, one of the node faults.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string FaultCode { get; set; } = "";

    /// <summary>The sentence that goes with the fault, in fixed words.</summary>
    [MemoryPackOrder(3)]
    public string FaultMessage { get; set; } = "";

    /// <summary>
    /// The node's pre-check of the export (<c>compare</c>, <c>kernel</c>); null when the copy read no
    /// export.
    /// </summary>
    [MemoryPackOrder(4)]
    public ProofExportCheckData? Precheck { get; set; }

    /// <summary>The SHA-256 of the export the copy read, after decompression; null when it read none to its end.</summary>
    [MemoryPackOrder(5)]
    public string? ExportSha256 { get; set; }

    /// <summary>The SHA-256 of the challenge's export the copy read; null when it read none.</summary>
    [MemoryPackOrder(6)]
    public string? ChallengeExportSha256 { get; set; }

    /// <summary>
    /// A refusal found beside the pre-check's codes (<c>export_size_mismatch</c>,
    /// <c>export_digest_mismatch</c>, <c>load_error</c>); empty otherwise.
    /// </summary>
    [ToString]
    [MemoryPackOrder(7)]
    public string Refusal { get; set; } = "";

    /// <summary>How the program ended; null when no program started.</summary>
    [MemoryPackOrder(8)]
    public ProofEndingData? Ending { get; set; }

    /// <summary>How the copy ended, classified.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public string Execution { get; set; } = "";

    /// <summary>What the copy came to; <c>undetermined</c> unless it completed.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public string Outcome { get; set; } = "";

    /// <summary>
    /// Per main theorem, the axioms it uses as the comparator's audit reported them (<c>compare</c>); empty
    /// otherwise.
    /// </summary>
    [MemoryPackOrder(11)]
    public List<ProofTheoremData> Theorems { get; set; } = [];

    /// <summary>The modules replayed (<c>fast</c>); 0 otherwise.</summary>
    [ToString]
    [MemoryPackOrder(12)]
    public int Modules { get; set; }

    /// <summary>The copy's wall time, whole tree, in seconds; null when no program started.</summary>
    [ToString]
    [MemoryPackOrder(13)]
    public double? Seconds { get; set; }

    /// <summary>The tree's peak as the node's platform measures it; null when none was measured.</summary>
    [ToString]
    [MemoryPackOrder(14)]
    public long? PeakBytes { get; set; }

    /// <summary>The caps the copy ran under; null when it ran under none.</summary>
    [MemoryPackOrder(15)]
    public ProofCapsData? Caps { get; set; }

    /// <summary><c>bwrap</c> or <c>none</c>.</summary>
    [ToString]
    [MemoryPackOrder(16)]
    public string Sandbox { get; set; } = "";

    #endregion
}
