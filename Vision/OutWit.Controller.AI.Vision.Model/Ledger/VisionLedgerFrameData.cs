using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Ledger;

/// <summary>
/// One frame of a settled chunk: its status, the structural check it failed, its label digest in the
/// settled answer and that answer's objects.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionLedgerFrameData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionLedgerFrameData other)
            return false;

        return Frame.Is(other.Frame)
               && Status.Is(other.Status)
               && Structural.Is(other.Structural)
               && LabelDigest.Is(other.LabelDigest)
               && Objects.Is(other.Objects);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionLedgerFrameData Clone()
    {
        return new VisionLedgerFrameData
        {
            Frame = Frame,
            Status = Status,
            Structural = Structural,
            LabelDigest = LabelDigest,
            Objects = [.. Objects.Select(item => item.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary>The frame.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Frame { get; set; }

    /// <summary>Its status: one of <see cref="VisionRunWords.STATUSES"/>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Status { get; set; } = "";

    /// <summary>The structural check it failed (<see cref="VisionRunWords.STRUCTURAL_WORDS"/>); empty unless its status is <c>structural</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Structural { get; set; } = "";

    /// <summary>Its label digest in the settled answer; empty when the chunk has none.</summary>
    [MemoryPackOrder(3)]
    public string LabelDigest { get; set; } = "";

    /// <summary>The settled answer's objects, by ascending <c>pass_index</c>; empty unless its status is <c>ok</c>.</summary>
    [MemoryPackOrder(4)]
    public List<VisionLedgerObjectData> Objects { get; set; } = [];

    #endregion
}
