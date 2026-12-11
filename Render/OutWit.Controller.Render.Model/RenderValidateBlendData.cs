using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.Render.Model;

/// <summary>
/// Validation result for one uploaded .blend scene.
/// </summary>
[JobDocumentContract("render.validateBlend@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order — append new members at the END only, and deploy the server before any client that writes a new member (default MemoryPack mode rejects payloads with unknown members).
public partial class RenderValidateBlendData : ModelBase
{
    #region Properties

    /// <summary>
    /// Whether the scene is currently considered portable and valid for the supported remote render flow.
    /// </summary>
    [MemoryPackOrder(0)]
    public bool IsValid { get; set; }

    /// <summary>
    /// Validation issues that block the current remote render flow. A file the scene refers to is named
    /// relative to the scene (//textures/wood.png) when it lies beside it, else by its file name alone:
    /// never by a path of the machine that validated it.
    /// </summary>
    [MemoryPackOrder(1)]
    public List<string> Issues { get; set; } = [];

    /// <summary>
    /// Validation findings that do not currently block the remote render flow but may require user
    /// attention. Files are named as in Issues.
    /// </summary>
    [MemoryPackOrder(2)]
    public List<string> Warnings { get; set; } = [];

    /// <summary>
    /// The objects of the scene that renders, sorted by name: Blender type, pass_index and whether they
    /// are hidden from renders. Appended for wire back-compat (old readers ignore it).
    /// </summary>
    [MemoryPackOrder(3)]
    public List<RenderObjectPassIndexData> Objects { get; set; } = [];

    /// <summary>
    /// The drivers whose expression is not a simple expression and so needs Python, which render nodes do
    /// not run: the property keeps the value the failed driver leaves. Each is named by its data path,
    /// e.g. objects["Sphere"].location[2]. Appended for wire back-compat.
    /// </summary>
    [MemoryPackOrder(4)]
    public List<string> ScriptedDrivers { get; set; } = [];

    /// <summary>
    /// The view layers of the scene that render: those with use on, or all of them when none is on (the
    /// render then switches them all on). Appended for wire back-compat.
    /// </summary>
    [MemoryPackOrder(5)]
    public List<string> RenderedViewLayers { get; set; } = [];

    /// <summary>
    /// The render engine the scene is set to, as Blender names it (CYCLES, BLENDER_EEVEE,
    /// BLENDER_WORKBENCH, ...); null when the scene could not be read. Appended for wire back-compat.
    /// </summary>
    [MemoryPackOrder(6)]
    public string? SceneEngine { get; set; }

    /// <summary>
    /// The scene's first frame (frame_start); null when the scene could not be read, or from a Render
    /// before 1.24.0. Appended for wire back-compat.
    /// </summary>
    [MemoryPackOrder(7)]
    public int? FrameStart { get; set; }

    /// <summary>
    /// The scene's last frame (frame_end); null as FrameStart. Appended for wire back-compat.
    /// </summary>
    [MemoryPackOrder(8)]
    public int? FrameEnd { get; set; }

    /// <summary>
    /// The scene's frame step (frame_step), which only a render of the scene's own animation goes by;
    /// null as FrameStart. Appended for wire back-compat.
    /// </summary>
    [MemoryPackOrder(9)]
    public int? FrameStep { get; set; }

    /// <summary>
    /// The scene's resolution x in pixels, before its percentage (resolution_x); null as FrameStart.
    /// Appended for wire back-compat.
    /// </summary>
    [MemoryPackOrder(10)]
    public int? ResolutionX { get; set; }

    /// <summary>
    /// The scene's resolution y in pixels, before its percentage (resolution_y); null as FrameStart.
    /// Appended for wire back-compat.
    /// </summary>
    [MemoryPackOrder(11)]
    public int? ResolutionY { get; set; }

    /// <summary>
    /// The scene's resolution percentage (resolution_percentage): a render at the scene's own resolution
    /// is ResolutionX * ResolutionPercentage / 100 pixels wide and ResolutionY * ResolutionPercentage / 100
    /// high, each rounded down; null as FrameStart. Appended for wire back-compat.
    /// </summary>
    [MemoryPackOrder(12)]
    public int? ResolutionPercentage { get; set; }

    /// <summary>
    /// The scene's Cycles samples (cycles.samples) when its engine is Cycles; null for any other engine,
    /// and as FrameStart. Appended for wire back-compat.
    /// </summary>
    [MemoryPackOrder(13)]
    public int? CyclesSamples { get; set; }

    #endregion

    #region ModelBase

    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not RenderValidateBlendData other)
            return false;

        return IsValid.Is(other.IsValid)
               && Issues.Is(other.Issues)
               && Warnings.Is(other.Warnings)
               && Objects.Is(other.Objects)
               && ScriptedDrivers.Is(other.ScriptedDrivers)
               && RenderedViewLayers.Is(other.RenderedViewLayers)
               && SceneEngine.Is(other.SceneEngine)
               && FrameStart.Is(other.FrameStart)
               && FrameEnd.Is(other.FrameEnd)
               && FrameStep.Is(other.FrameStep)
               && ResolutionX.Is(other.ResolutionX)
               && ResolutionY.Is(other.ResolutionY)
               && ResolutionPercentage.Is(other.ResolutionPercentage)
               && CyclesSamples.Is(other.CyclesSamples);
    }

    public override ModelBase Clone()
    {
        return new RenderValidateBlendData
        {
            IsValid = IsValid,
            Issues = [.. Issues],
            Warnings = [.. Warnings],
            Objects = Objects.Select(me => me.Clone()).ToList(),
            ScriptedDrivers = [.. ScriptedDrivers],
            RenderedViewLayers = [.. RenderedViewLayers],
            SceneEngine = SceneEngine,
            FrameStart = FrameStart,
            FrameEnd = FrameEnd,
            FrameStep = FrameStep,
            ResolutionX = ResolutionX,
            ResolutionY = ResolutionY,
            ResolutionPercentage = ResolutionPercentage,
            CyclesSamples = CyclesSamples
        };
    }

    #endregion
}
