using System.Text.RegularExpressions;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// How the validation names a file without naming the machine that validated it. A node opens the scene
/// from its own work folder, so a path Blender resolves there (<c>bpy.path.abspath</c>) is a path of the
/// node: its folders, often its user's name. The validation names a file relative to the scene instead
/// (<c>//textures/wood.png</c>) when it lies in the scene's folder, else by its file name alone.
///
/// Two layers: <see cref="BuildDisplayPathPython"/> gives the validation script a <c>display_path</c>
/// helper that every message passes its path through, and <see cref="Scrub"/> holds every message to the
/// same rule on the .NET side, Blender's own error output included.
/// </summary>
internal static class RenderNodePaths
{
    #region Constants

    /// <summary>The prefix Blender gives a path relative to the scene's folder.</summary>
    public const string SCENE_RELATIVE_PREFIX = "//";

    /// <summary>
    /// An absolute path in text: a Windows drive path (<c>C:\...</c>, <c>C:/...</c>), a UNC path, or a POSIX
    /// path (<c>/home/...</c>; not <c>//...</c>, which is relative to the scene, nor <c>a/b</c> or a URL).
    /// It runs to the next quote, line end or end of text, so folders with spaces are taken whole.
    /// </summary>
    private static readonly Regex ABSOLUTE_PATH = new(
        @"(?<![A-Za-z0-9_])[A-Za-z]:[\\/][^'""\r\n]*"
        + @"|(?<![\w\\/])\\\\[^\\/'""\r\n]+[\\/][^'""\r\n]*"
        + @"|(?<![\w\\/:.~])/(?=[^/\\\s'""])[^'""\r\n]*",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly char[] SEPARATORS = ['/', '\\'];

    private static readonly char[] TOKEN_ENDS = ['\'', '"', '\r', '\n'];

    #endregion

    #region Functions

    /// <summary>
    /// The Python of <c>display_path(path)</c>, for the validation script: a path Blender gave
    /// (resolved or as the scene stores it) as the validation may show it.
    /// </summary>
    /// <returns>The script lines; they import what they use.</returns>
    public static IReadOnlyList<string> BuildDisplayPathPython()
    {
        return
        [
            "import bpy, os, re",
            "_outwit_scene_dir = os.path.normpath(os.path.dirname(bpy.data.filepath)) if bpy.data.filepath else ''",
            "def display_path(path):",
            "    text = str(path or '')",
            "    if not text:",
            "        return ''",
            "    if text.startswith('//'):",
            "        return '//' + text[2:].replace('\\\\', '/')",
            "    if _outwit_scene_dir and os.path.isabs(text):",
            "        try:",
            "            relative = os.path.relpath(os.path.normpath(text), _outwit_scene_dir)",
            "        except ValueError:",
            "            relative = ''",
            "        if relative and relative != os.curdir and not os.path.isabs(relative) and relative.split(os.sep)[0] != os.pardir:",
            "            return '//' + relative.replace(os.sep, '/')",
            "    parts = [part for part in re.split(r'[\\\\/]+', text) if part]",
            "    return parts[-1] if parts else ''"
        ];
    }

    /// <summary>
    /// A message with every path of the machine taken out: a path inside the scene's folder becomes
    /// <c>//relative/path</c>, any other absolute path its last segment (the file's name).
    /// </summary>
    /// <param name="text">The message.</param>
    /// <param name="sceneFilePath">The scene file the validation opened, or null when there is none.</param>
    /// <returns>The message as the validation may return it.</returns>
    public static string Scrub(string? text, string? sceneFilePath)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var result = text;
        var sceneFolder = SceneFolder(sceneFilePath);
        if (sceneFolder != null)
            result = RelativeToScene(result, sceneFolder);

        return ABSOLUTE_PATH.Replace(result, match => LastSegment(match.Value));
    }

    /// <summary>
    /// <see cref="Scrub"/> over every message of a list.
    /// </summary>
    /// <param name="texts">The messages.</param>
    /// <param name="sceneFilePath">The scene file the validation opened.</param>
    /// <returns>The messages as the validation may return them.</returns>
    public static List<string> Scrub(IEnumerable<string> texts, string? sceneFilePath)
    {
        return texts.Select(text => Scrub(text, sceneFilePath)).ToList();
    }

    #endregion

    #region Tools

    private static string? SceneFolder(string? sceneFilePath)
    {
        if (string.IsNullOrWhiteSpace(sceneFilePath))
            return null;

        try
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(sceneFilePath))?.TrimEnd(SEPARATORS);

            // A scene at the root of a drive has no folder to name relative to: its paths become names.
            return string.IsNullOrEmpty(folder) || folder.EndsWith(':') ? null : folder;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Every path that starts in the scene's folder (written with either separator) becomes
    /// <c>//</c> and the rest of the path, with forward slashes.
    /// </summary>
    private static string RelativeToScene(string text, string sceneFolder)
    {
        foreach (var form in new[] { sceneFolder.Replace('\\', '/'), sceneFolder.Replace('/', '\\') }.Distinct())
        {
            var start = 0;
            while (start < text.Length)
            {
                var index = text.IndexOf(form, start, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                    break;

                var after = index + form.Length;
                if (after >= text.Length || Array.IndexOf(SEPARATORS, text[after]) < 0)
                {
                    start = after;
                    continue;
                }

                var end = text.IndexOfAny(TOKEN_ENDS, after);
                if (end < 0)
                    end = text.Length;

                var relative = SCENE_RELATIVE_PREFIX + text[(after + 1)..end].Replace('\\', '/');
                text = text[..index] + relative + text[end..];
                start = index + relative.Length;
            }
        }

        return text;
    }

    private static string LastSegment(string path)
    {
        var parts = path.Split(SEPARATORS, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? string.Empty : parts[^1];
    }

    #endregion
}
