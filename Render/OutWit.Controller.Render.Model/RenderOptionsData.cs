using MemoryPack;
using OutWit.Cloud.Documents;
using OutWit.Common.Abstract;
using OutWit.Common.Values;

namespace OutWit.Controller.Render.Model;

/// <summary>
/// Rendering parameters: format, engine, and quality settings.
/// Shared between SDK, controller, and plugins.
/// </summary>
[JobDocumentContract("render.options@1")]
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order — append new members at the END only, and deploy the server before any client that writes a new member (default MemoryPack mode rejects payloads with unknown members).
public partial class RenderOptionsData : ModelBase
{
    #region Properties

    /// <summary>
    /// Output image format.
    /// </summary>
    [MemoryPackOrder(0)]
    public RenderFormat Format { get; set; } = RenderFormat.PNG;

    /// <summary>
    /// Render engine.
    /// </summary>
    [MemoryPackOrder(1)]
    public RenderEngine Engine { get; set; } = RenderEngine.Cycles;

    /// <summary>
    /// Sample count. 0 = use scene default.
    /// </summary>
    [MemoryPackOrder(2)]
    public int Samples { get; set; }

    /// <summary>
    /// Output width. 0 = use scene default.
    /// </summary>
    [MemoryPackOrder(3)]
    public int ResolutionX { get; set; }

    /// <summary>
    /// Output height. 0 = use scene default.
    /// </summary>
    [MemoryPackOrder(4)]
    public int ResolutionY { get; set; }

    /// <summary>
    /// Apply denoising to the rendered image.
    /// </summary>
    [MemoryPackOrder(5)]
    public bool Denoise { get; set; }

    /// <summary>
    /// Persistent-batch chunk size: how many frames/tiles Render.SplitBatched groups into one chunk
    /// (each chunk renders in a single Blender process). 0 = use the per-engine default (Render.Split
    /// derives it from <see cref="Engine"/>). Declared last so the wire format stays backward
    /// compatible — callers (plugin/SDK) that don't set it deserialize to 0 and get the default.
    /// </summary>
    [MemoryPackOrder(6)]
    public int BatchSize { get; set; }

    /// <summary>
    /// Output colour channels. <see cref="RenderColorMode.Default"/> reproduces legacy behaviour
    /// (RGB for PNG/JPEG, scene default for EXR). Declared after <see cref="BatchSize"/> so the wire
    /// format stays backward compatible — old callers deserialize to Default and render as before.
    /// </summary>
    [MemoryPackOrder(7)]
    public RenderColorMode ColorMode { get; set; } = RenderColorMode.Default;

    /// <summary>
    /// Whether the film/world background is rendered transparent.
    /// <see cref="RenderFilmTransparency.Default"/> leaves the scene's own setting untouched. Appended
    /// for wire back-compat.
    /// </summary>
    [MemoryPackOrder(8)]
    public RenderFilmTransparency FilmTransparent { get; set; } = RenderFilmTransparency.Default;

    /// <summary>
    /// Output bit depth. <see cref="RenderColorDepth.Default"/> leaves the scene/format default
    /// untouched. Appended for wire back-compat.
    /// </summary>
    [MemoryPackOrder(9)]
    public RenderColorDepth ColorDepth { get; set; } = RenderColorDepth.Default;

    /// <summary>
    /// Writes Cycles' object index pass (each pixel's <c>pass_index</c> of the object it shows, 0 for
    /// none) on every view layer of the scene. Cycles only, and only in a multilayer EXR
    /// (<see cref="RenderFormat.EXRMultiLayer"/>): preflight refuses it otherwise, and the render
    /// leaves it off for Eevee and Grease Pencil, which write no such pass. Appended last for wire
    /// back-compat: old callers deserialize to false and render as before.
    /// </summary>
    [MemoryPackOrder(10)]
    public bool PassObjectIndex { get; set; }

    #endregion

    #region ModelBase

    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not RenderOptionsData other)
            return false;

        return Format.Is(other.Format)
               && Engine.Is(other.Engine)
               && Samples.Is(other.Samples)
               && ResolutionX.Is(other.ResolutionX)
               && ResolutionY.Is(other.ResolutionY)
               && Denoise.Is(other.Denoise)
               && BatchSize.Is(other.BatchSize)
               && ColorMode.Is(other.ColorMode)
               && FilmTransparent.Is(other.FilmTransparent)
               && ColorDepth.Is(other.ColorDepth)
               && PassObjectIndex.Is(other.PassObjectIndex);
    }

    public override ModelBase Clone()
    {
        return new RenderOptionsData
        {
            Format = Format,
            Engine = Engine,
            Samples = Samples,
            ResolutionX = ResolutionX,
            ResolutionY = ResolutionY,
            Denoise = Denoise,
            BatchSize = BatchSize,
            ColorMode = ColorMode,
            FilmTransparent = FilmTransparent,
            ColorDepth = ColorDepth,
            PassObjectIndex = PassObjectIndex
        };
    }

    #endregion
}
