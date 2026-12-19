using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// What one challenge came to: whether it elaborates on the profile, and its export under the package's
/// axiom policy.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
internal sealed partial class ProofChallengeRowData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofChallengeRowData other)
            return false;

        return Index.Is(other.Index)
               && Key.Is(other.Key)
               && ExportKey.Is(other.ExportKey)
               && Ticket.Is(other.Ticket)
               && Verdict.Is(other.Verdict)
               && Execution.Is(other.Execution)
               && Message.Is(other.Message)
               && Errors.Is(other.Errors)
               && Export.Check(other.Export)
               && Seconds.Is(other.Seconds, tolerance)
               && PeakBytes.Is(other.PeakBytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofChallengeRowData Clone()
    {
        return new ProofChallengeRowData
        {
            Index = Index,
            Key = Key,
            ExportKey = ExportKey,
            Ticket = Ticket,
            Verdict = Verdict,
            Execution = Execution,
            Message = Message,
            Errors = Errors,
            Export = Export?.Clone(),
            Seconds = Seconds,
            PeakBytes = PeakBytes
        };
    }

    #endregion

    #region Properties

    /// <summary>The entry's place in its run.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Index { get; set; }

    /// <summary>The challenge key.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Key { get; set; } = "";

    /// <summary>The key of the export: the challenge and the axiom policy.</summary>
    [MemoryPackOrder(2)]
    public string ExportKey { get; set; } = "";

    /// <summary>The ticket of the package the row answers.</summary>
    [MemoryPackOrder(3)]
    public string Ticket { get; set; } = "";

    /// <summary><c>accepted</c>: the challenge elaborated; <c>challenge_error</c>: it gave an error; <c>undetermined</c>: the elaboration did not complete.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Verdict { get; set; } = "";

    /// <summary>How the elaboration ended, or the export of a challenge that elaborated, when that did not complete.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Execution { get; set; } = "";

    /// <summary>Lean's first error, or why there is no export, normalised; empty when neither.</summary>
    [MemoryPackOrder(6)]
    public string Message { get; set; } = "";

    /// <summary>The errors Lean gave.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public int Errors { get; set; }

    /// <summary>The export; null when there is none.</summary>
    [ToString]
    [MemoryPackOrder(8)]
    public ProofExportBlobData? Export { get; set; }

    /// <summary>The seconds of the elaboration and the export.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public double Seconds { get; set; }

    /// <summary>The largest peak of their process trees.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public long PeakBytes { get; set; }

    #endregion
}
