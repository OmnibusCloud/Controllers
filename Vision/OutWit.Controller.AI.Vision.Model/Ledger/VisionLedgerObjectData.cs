using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Ledger;

/// <summary>
/// One object of a settled frame, as the report needs it: its <c>pass_index</c> and its pixels.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionLedgerObjectData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionLedgerObjectData other)
            return false;

        return PassIndex.Is(other.PassIndex)
               && Pixels.Is(other.Pixels);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionLedgerObjectData Clone()
    {
        return new VisionLedgerObjectData { PassIndex = PassIndex, Pixels = Pixels };
    }

    #endregion

    #region Properties

    /// <summary>The object's <c>pass_index</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int PassIndex { get; set; }

    /// <summary>Its visible pixels.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public long Pixels { get; set; }

    #endregion
}
