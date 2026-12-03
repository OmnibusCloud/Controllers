using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// What one confirmation came to, in the words of the documents: the comparator's outcome and how it
/// ended, or why its input was not taken.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
internal sealed partial class ProofConfirmRowData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofConfirmRowData other)
            return false;

        return Index.Is(other.Index)
               && Key.Is(other.Key)
               && Ticket.Is(other.Ticket)
               && Result.Is(other.Result)
               && Outcome.Is(other.Outcome)
               && Execution.Is(other.Execution)
               && Refusal.Is(other.Refusal)
               && Message.Is(other.Message)
               && SolutionSha256.Is(other.SolutionSha256)
               && ChallengeSha256.Is(other.ChallengeSha256)
               && Seconds.Is(other.Seconds, tolerance)
               && PeakBytes.Is(other.PeakBytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofConfirmRowData Clone()
    {
        return new ProofConfirmRowData
        {
            Index = Index,
            Key = Key,
            Ticket = Ticket,
            Result = Result,
            Outcome = Outcome,
            Execution = Execution,
            Refusal = Refusal,
            Message = Message,
            SolutionSha256 = SolutionSha256,
            ChallengeSha256 = ChallengeSha256,
            Seconds = Seconds,
            PeakBytes = PeakBytes
        };
    }

    #endregion

    #region Properties

    /// <summary>The confirmation's place in its run.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Index { get; set; }

    /// <summary>The confirmation key.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Key { get; set; } = "";

    /// <summary>The ticket of the package the row answers.</summary>
    [MemoryPackOrder(2)]
    public string Ticket { get; set; } = "";

    /// <summary><c>confirmed</c>, <c>refused</c>, or empty when there is no answer.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Result { get; set; } = "";

    /// <summary>The comparator's outcome; <c>undetermined</c> when it did not complete or did not run.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Outcome { get; set; } = "";

    /// <summary>How the comparator ended; <c>none</c> when it did not run.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Execution { get; set; } = "";

    /// <summary>The code of why the input was not taken; empty when it was.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public string Refusal { get; set; } = "";

    /// <summary>What decided it, normalised; empty when nothing did.</summary>
    [MemoryPackOrder(7)]
    public string Message { get; set; } = "";

    /// <summary>The SHA-256 of the item's export as read here; empty when it was not read whole.</summary>
    [MemoryPackOrder(8)]
    public string SolutionSha256 { get; set; } = "";

    /// <summary>The SHA-256 of the challenge's export as read here; empty when it was not read whole.</summary>
    [MemoryPackOrder(9)]
    public string ChallengeSha256 { get; set; } = "";

    /// <summary>The comparator's seconds.</summary>
    [ToString]
    [MemoryPackOrder(10)]
    public double Seconds { get; set; }

    /// <summary>The peak of its process tree.</summary>
    [ToString]
    [MemoryPackOrder(11)]
    public long PeakBytes { get; set; }

    #endregion
}
