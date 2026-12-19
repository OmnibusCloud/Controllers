using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// One class of a manifest (<c>vision-manifest/1</c>), as COCO's <c>categories</c> carries it.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionCategoryData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionCategoryData other)
            return false;

        return Id.Is(other.Id)
               && Name.Is(other.Name)
               && Supercategory.Is(other.Supercategory);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionCategoryData Clone()
    {
        return new VisionCategoryData { Id = Id, Name = Name, Supercategory = Supercategory };
    }

    #endregion

    #region Properties

    /// <summary><c>id</c>: 1..65,535, unique in the manifest.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Id { get; set; }

    /// <summary><c>name</c>: 1..64 characters, unique in the manifest.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Name { get; set; } = "";

    /// <summary><c>supercategory</c>: at most 64 characters; empty when the manifest gives none.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Supercategory { get; set; } = "";

    #endregion
}
