using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// A template's manifest (<c>vision-manifest/1</c>) as <see cref="VisionManifestReader"/> takes it: the
/// dataset's name, its classes, the <c>pass_index</c> of every instance that may appear with its class
/// (the class map), and the text the dataset carries to COCO's <c>info</c> and <c>licenses</c> and to the
/// report, never interpreted.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionManifestData : ModelBase
{
    #region Functions

    /// <summary>
    /// The class of a <c>pass_index</c>.
    /// </summary>
    /// <param name="passIndex">The value.</param>
    /// <returns>Its category's id; null when the manifest does not list it.</returns>
    public int? CategoryOf(int passIndex)
    {
        foreach (var instance in Instances)
        {
            if (instance.PassIndex == passIndex)
                return instance.CategoryId;
        }

        return null;
    }

    /// <summary>
    /// The class of every <c>pass_index</c> the manifest lists: what a reader of many frames looks objects up in,
    /// where <see cref="CategoryOf"/> walks the list for each.
    /// </summary>
    /// <returns>The category's id by <c>pass_index</c>.</returns>
    public IReadOnlyDictionary<int, int> CategoryMap()
    {
        var map = new Dictionary<int, int>(Instances.Count);
        foreach (var instance in Instances)
            map.TryAdd(instance.PassIndex, instance.CategoryId);

        return map;
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionManifestData other)
            return false;

        return Name.Is(other.Name)
               && Categories.Is(other.Categories)
               && Instances.Is(other.Instances)
               && Parameters.Is(other.Parameters)
               && Licence.Is(other.Licence)
               && Description.Is(other.Description);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionManifestData Clone()
    {
        return new VisionManifestData
        {
            Name = Name,
            Categories = [.. Categories.Select(item => item.Clone())],
            Instances = [.. Instances.Select(item => item.Clone())],
            Parameters = [.. Parameters.Select(item => item.Clone())],
            Licence = Licence,
            Description = Description
        };
    }

    #endregion

    #region Properties

    /// <summary><c>name</c>: the dataset's name, 1..64 characters.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Name { get; set; } = "";

    /// <summary><c>categories</c>: 1..1,000 classes, in the manifest's order.</summary>
    [MemoryPackOrder(1)]
    public List<VisionCategoryData> Categories { get; set; } = [];

    /// <summary><c>instances</c>: every <c>pass_index</c> that may appear, in the manifest's order.</summary>
    [MemoryPackOrder(2)]
    public List<VisionInstanceData> Instances { get; set; } = [];

    /// <summary><c>parameters</c>: what the rig randomises, as the author says it.</summary>
    [MemoryPackOrder(3)]
    public List<VisionParameterData> Parameters { get; set; } = [];

    /// <summary><c>licence</c>: the dataset's licence, at most 4 KB; empty when the manifest gives none.</summary>
    [MemoryPackOrder(4)]
    public string Licence { get; set; } = "";

    /// <summary><c>description</c>: at most 4 KB; empty when the manifest gives none.</summary>
    [MemoryPackOrder(5)]
    public string Description { get; set; } = "";

    #endregion
}
