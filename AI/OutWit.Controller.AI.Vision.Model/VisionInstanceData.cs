using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// One instance of a manifest (<c>vision-manifest/1</c>): a <c>pass_index</c> that may appear in a
/// frame, and its class. An instance is an object with its own <c>pass_index</c>.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionInstanceData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionInstanceData other)
            return false;

        return PassIndex.Is(other.PassIndex)
               && CategoryId.Is(other.CategoryId);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionInstanceData Clone()
    {
        return new VisionInstanceData { PassIndex = PassIndex, CategoryId = CategoryId };
    }

    #endregion

    #region Properties

    /// <summary><c>pass_index</c>: 1..32,767, unique in the manifest.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int PassIndex { get; set; }

    /// <summary><c>category_id</c>: one of the manifest's categories.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int CategoryId { get; set; }

    #endregion
}
