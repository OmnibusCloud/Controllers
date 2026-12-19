using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// One <c>pass_index</c> of a template's inventory, as a preflight counts it: how many objects carry it,
/// and how many of those are hidden from renders. Objects are counted, never named.
/// <para>
/// Published into the platform's job document vocabulary as <c>vision.inventoryEntry@1</c>, as a part
/// of the preflight's document.
/// </para>
/// </summary>
[JobDocumentContract("vision.inventoryEntry@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionInventoryEntryData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionInventoryEntryData other)
            return false;

        return PassIndex.Is(other.PassIndex)
               && Objects.Is(other.Objects)
               && Hidden.Is(other.Hidden);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionInventoryEntryData Clone()
    {
        return new VisionInventoryEntryData { PassIndex = PassIndex, Objects = Objects, Hidden = Hidden };
    }

    #endregion

    #region Properties

    /// <summary>The <c>pass_index</c>, not 0.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int PassIndex { get; set; }

    /// <summary>The objects that carry it.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int Objects { get; set; }

    /// <summary>Of those, the ones hidden from renders.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int Hidden { get; set; }

    #endregion
}
