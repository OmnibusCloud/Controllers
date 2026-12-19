using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What one copy of <c>Proof.ChallengeExport</c> returns for a <c>replay</c>: whether the challenge elaborated on the
/// revision's profile (<c>challenge_error</c> with Lean's first error, normalised, when it did not), its export packed
/// as a blob with its identity and the structural pre-check's verdict and counts, how the copy ended, and what it
/// cost. Nothing names the machine or its platform.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofChallengeExportData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofChallengeExportData other)
            return false;

        return Ticket.Is(other.Ticket)
               && FaultCode.Is(other.FaultCode)
               && FaultMessage.Is(other.FaultMessage)
               && Execution.Is(other.Execution)
               && Refusal.Is(other.Refusal)
               && Message.Is(other.Message)
               && Export.Check(other.Export)
               && Precheck.Check(other.Precheck)
               && Seconds.Is(other.Seconds, tolerance)
               && PeakBytes.Is(other.PeakBytes)
               && Caps.Check(other.Caps)
               && Sandbox.Is(other.Sandbox);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofChallengeExportData Clone()
    {
        return new ProofChallengeExportData
        {
            Ticket = Ticket,
            FaultCode = FaultCode,
            FaultMessage = FaultMessage,
            Execution = Execution,
            Refusal = Refusal,
            Message = Message,
            Export = Export?.Clone(),
            Precheck = Precheck?.Clone(),
            Seconds = Seconds,
            PeakBytes = PeakBytes,
            Caps = Caps?.Clone(),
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

    /// <summary>How the copy ended, classified.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Execution { get; set; } = "";

    /// <summary><c>challenge_error</c> when the challenge does not elaborate on the profile; empty otherwise.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Refusal { get; set; } = "";

    /// <summary>Lean's first error of a <c>challenge_error</c>, or why the copy did not complete, normalised and cut; empty otherwise.</summary>
    [MemoryPackOrder(5)]
    public string Message { get; set; } = "";

    /// <summary>The export, packed as a blob, with its identity after decompression; null when none was made whole.</summary>
    [MemoryPackOrder(6)]
    public ProofExportBlobData? Export { get; set; }

    /// <summary>The structural pre-check of the export; null when there is no export.</summary>
    [MemoryPackOrder(7)]
    public ProofExportCheckData? Precheck { get; set; }

    /// <summary>The copy's wall-clock seconds; null when nothing ran.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public double? Seconds { get; set; }

    /// <summary>The largest peak of any of its process trees; null when none was measured.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public long? PeakBytes { get; set; }

    /// <summary>The caps the copy ran under.</summary>
    [MemoryPackOrder(10)]
    public ProofCapsData? Caps { get; set; }

    /// <summary>The sandbox the copy's programs ran in: <c>none</c> (the challenge is elaborated as a check's is); empty when none started.</summary>
    [ToString]
    [MemoryPackOrder(11)]
    public string Sandbox { get; set; } = "";

    #endregion
}
