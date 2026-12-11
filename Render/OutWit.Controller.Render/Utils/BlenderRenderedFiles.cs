using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// Where Blender puts the file of a frame it rendered: <c>-o &lt;base&gt;</c> gets the frame number,
/// four digits at least, and the format's extension appended (<c>f_0001.png</c>). Extracted from
/// <see cref="BlenderRunner"/>.
/// </summary>
internal static class BlenderRenderedFiles
{
    #region Functions

    /// <summary>
    /// The file Blender wrote for a frame.
    /// </summary>
    /// <param name="outputBasePath">The <c>-o</c> base the render was given.</param>
    /// <param name="frame">The frame.</param>
    /// <param name="format">The format the render wrote.</param>
    /// <returns>The file's path; null when there is no such file.</returns>
    public static string? Find(string outputBasePath, int frame, RenderFormat format)
    {
        var ext = BlenderRenderArgsBuilder.FormatToExtension(format);
        var dir = Path.GetDirectoryName(outputBasePath) ?? ".";
        var baseName = Path.GetFileName(outputBasePath);

        // Blender appends frame number as 4-digit suffix: output0001.png
        var candidates = new[]
        {
            $"{outputBasePath}{frame:D4}{ext}",
            Path.Combine(dir, $"{baseName}{frame:D4}{ext}"),
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// Deletes the file Blender wrote for a frame, when there is one. Best effort.
    /// </summary>
    /// <param name="outputBasePath">The <c>-o</c> base the render was given.</param>
    /// <param name="frame">The frame.</param>
    /// <param name="format">The format the render wrote.</param>
    public static void Delete(string outputBasePath, int frame, RenderFormat format)
    {
        var renderedPath = Find(outputBasePath, frame, format);
        if (renderedPath != null && File.Exists(renderedPath))
        {
            try
            {
                File.Delete(renderedPath);
            }
            catch
            {
            }
        }
    }

    #endregion
}
