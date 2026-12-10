namespace OutWit.Controller.Render.Model;

/// <summary>
/// Output image format for rendering.
/// APPEND-ONLY: values travel as MemoryPack ints — never reorder or remove members.
/// </summary>
public enum RenderFormat
{
    PNG,
    EXR,
    JPEG,
    TIFF,
    WEBP,

    /// <summary>
    /// Multilayer OpenEXR: every pass of every rendered view layer in one file (with the pinned Blender
    /// 5.1 a multipart file, one part per pass), ZIP-compressed, half float unless ColorDepth asks for
    /// 32-bit. Frames and stills only: tiled stills and video keep PNG/JPEG. Needs Render 1.24.0 or later
    /// on the node: an older node does not know the value and writes a PNG, which Render.Collect and
    /// Render.CollectStill refuse.
    /// </summary>
    EXRMultiLayer
}
