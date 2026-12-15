using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Ledger;

/// <summary>
/// One fan-out of a run in numbers: what it was asked for and what came back, counted in chunks. It
/// names no chunk and no machine.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionLedgerFanOutData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionLedgerFanOutData other)
            return false;

        return Round.Is(other.Round)
               && Chunks.Is(other.Chunks)
               && Copies.Is(other.Copies)
               && Selected.Is(other.Selected)
               && Complete.Is(other.Complete)
               && Unanswered.Is(other.Unanswered)
               && Reason.Is(other.Reason);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionLedgerFanOutData Clone()
    {
        return new VisionLedgerFanOutData
        {
            Round = Round,
            Chunks = Chunks,
            Copies = Copies,
            Selected = Selected,
            Complete = Complete,
            Unanswered = Unanswered,
            Reason = Reason
        };
    }

    #endregion

    #region Properties

    /// <summary>The round: one of <see cref="VisionRunWords.ROUNDS"/>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Round { get; set; } = "";

    /// <summary>The chunks it gave out.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int Chunks { get; set; }

    /// <summary>The answers a selected chunk was asked for: 2 where a share is sampled and in the repair round, 3 in a dispute, 1 for a preview.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int Copies { get; set; }

    /// <summary>The chunks asked for that many answers.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public int Selected { get; set; }

    /// <summary>The selected chunks that came back with that many taken answers, or more.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int Complete { get; set; }

    /// <summary>The chunks no taken answer came back for.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public int Unanswered { get; set; }

    /// <summary>
    /// Why the round sent its chunks, for a round that says it: the recheck round's word of
    /// <see cref="VisionRunWords.RECHECK_REASONS"/> when it sent any; null otherwise. Added in 1.0.1: a
    /// ledger of 1.0.0 has none.
    /// </summary>
    [ToString]
    [MemoryPackOrder(6)]
    public string? Reason { get; set; }

    #endregion
}
