using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// A chunk as Blender left it on the node, from the attempt that rendered it
/// (<see cref="RenderAnnotatedRender"/>): the frames' resolution, where their files lie, and what rendered them.
/// </summary>
/// <param name="Width">The frames' width.</param>
/// <param name="Height">The frames' height.</param>
/// <param name="BlenderVersion">Blender's version (<c>Blender 5.1.0</c>); empty when it printed none.</param>
/// <param name="Backend">
/// The Cycles backend that rendered; null when Blender printed none. For the node's own log and its benchmark:
/// it goes into no row, archive or result.
/// </param>
/// <param name="ExrBase">The <c>-o</c> base of the EXRs.</param>
/// <param name="PngDir">The folder of the PNGs.</param>
internal sealed record RenderAnnotatedFrames(int Width, int Height, string BlenderVersion, RenderDevice? Backend, string ExrBase, string PngDir)
{
    #region Functions

    /// <summary>
    /// A frame's multilayer EXR.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <returns>Its path; null when Blender wrote none.</returns>
    public string? FindExr(int frame)
    {
        return BlenderRenderedFiles.Find(ExrBase, frame, RenderFormat.EXRMultiLayer);
    }

    /// <summary>
    /// The PNG the File Output node wrote for a frame.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <returns>Its path; null when there is none.</returns>
    public string? FindPng(int frame)
    {
        return RenderAnnotator.FindPng(PngDir, frame);
    }

    #endregion
}
