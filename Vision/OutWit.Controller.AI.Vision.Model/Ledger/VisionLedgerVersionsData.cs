using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Ledger;

/// <summary>
/// The versions a run ran with on the server: the controllers and models as it loaded them, and the
/// Blender runtime's asset release Render pins. What the nodes ran (the Blender version strings, the
/// EXR readers) is what their answers say (<see cref="VisionLedgerAnswerData"/>).
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionLedgerVersionsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionLedgerVersionsData other)
            return false;

        return Vision.Is(other.Vision)
               && VisionModel.Is(other.VisionModel)
               && Render.Is(other.Render)
               && RenderModel.Is(other.RenderModel)
               && Grid.Is(other.Grid)
               && BlenderAssetRelease.Is(other.BlenderAssetRelease);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionLedgerVersionsData Clone()
    {
        return new VisionLedgerVersionsData
        {
            Vision = Vision,
            VisionModel = VisionModel,
            Render = Render,
            RenderModel = RenderModel,
            Grid = Grid,
            BlenderAssetRelease = BlenderAssetRelease
        };
    }

    #endregion

    #region Properties

    /// <summary>The Vision controller's version, as the server loaded it.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Vision { get; set; } = "";

    /// <summary>The Vision Model's version.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string VisionModel { get; set; } = "";

    /// <summary>The Render controller's version.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Render { get; set; } = "";

    /// <summary>The Render Model's version.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string RenderModel { get; set; } = "";

    /// <summary>The Grid controller's version.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Grid { get; set; } = "";

    /// <summary>The asset release of the Blender runtime Render pins.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string BlenderAssetRelease { get; set; } = "";

    #endregion
}
