using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.Render.Model;

/// <summary>
/// One object of the scene that renders, as <c>Render.ValidateBlend</c> lists it: its name, Blender
/// type, <c>pass_index</c> (the value Cycles writes into the object index pass) and whether it is
/// hidden from renders.
/// </summary>
[JobDocumentContract("render.objectPassIndex@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order — append new members at the END only.
public partial class RenderObjectPassIndexData : ModelBase
{
    #region ModelBase

    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not RenderObjectPassIndexData other)
            return false;

        return Name.Is(other.Name)
               && Type.Is(other.Type)
               && PassIndex.Is(other.PassIndex)
               && HideRender.Is(other.HideRender);
    }

    public override RenderObjectPassIndexData Clone()
    {
        return new RenderObjectPassIndexData
        {
            Name = Name,
            Type = Type,
            PassIndex = PassIndex,
            HideRender = HideRender
        };
    }

    #endregion

    #region Properties

    /// <summary>
    /// The object's name in the scene.
    /// </summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Blender's object type, e.g. <c>MESH</c>, <c>CURVE</c>, <c>EMPTY</c>, <c>CAMERA</c>.
    /// </summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// The object's <c>pass_index</c>: the value of its pixels in the object index pass (0 = none).
    /// </summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int PassIndex { get; set; }

    /// <summary>
    /// Whether the object is hidden from renders (<c>hide_render</c>): it then writes no pixel.
    /// </summary>
    [ToString]
    [MemoryPackOrder(3)]
    public bool HideRender { get; set; }

    #endregion
}
