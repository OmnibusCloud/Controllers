using System.Reflection;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// The versions the server ran a job with, for the provenance: Vision's and its model's own, and Render's, Render's
/// model's and Grid's as the server loaded them (an assembly's version, three parts), with the release of the
/// Blender Render pins, read from the manifest of Render's module (the release of its <c>blender-</c> asset). A
/// version the server did not load, or a manifest that is not there, is written empty.
/// </summary>
internal static class VisionVersions
{
    #region Constants

    private const string RENDER = "OutWit.Controller.Render";

    private const string GRID = "OutWit.Controller.Grid";

    private const string MANIFEST = "controller.json";

    private const string BLENDER_ASSET = "blender-";

    private const string RELEASE_PREFIX = "gh-release://";

    #endregion

    #region Functions

    /// <summary>The versions of this process.</summary>
    /// <returns>The versions.</returns>
    public static VisionLedgerVersionsData Of()
    {
        var render = Loaded(RENDER);
        return new VisionLedgerVersionsData
        {
            Vision = ControllerBuildInfo.VERSION,
            VisionModel = VersionOf(typeof(VisionLedgerData).Assembly),
            Render = render == null ? "" : VersionOf(render),
            RenderModel = VersionOf(typeof(RenderAnnotatedBatchData).Assembly),
            Grid = Loaded(GRID) is { } grid ? VersionOf(grid) : "",
            BlenderAssetRelease = render == null ? "" : AssetRelease(render)
        };
    }

    /// <summary>The release of the Blender a module's manifest names: the third part of its asset's <c>gh-release://owner/repository/release/file</c>.</summary>
    /// <param name="manifest">The manifest's text.</param>
    /// <returns>The release; empty when the manifest names none.</returns>
    public static string AssetRelease(string manifest)
    {
        try
        {
            using var document = JsonDocument.Parse(manifest);
            if (!document.RootElement.TryGetProperty("dataAssets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                return "";

            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.ValueKind != JsonValueKind.Object
                    || !asset.TryGetProperty("id", out var id) || id.GetString() is not { } name || !name.StartsWith(BLENDER_ASSET, StringComparison.Ordinal)
                    || !asset.TryGetProperty("uri", out var uri) || uri.GetString() is not { } text || !text.StartsWith(RELEASE_PREFIX, StringComparison.Ordinal))
                    continue;

                var parts = text[RELEASE_PREFIX.Length..].Split('/');
                return parts.Length == 4 && parts[2].Length is > 0 and <= 64 ? parts[2] : "";
            }
        }
        catch (JsonException)
        {
            // A manifest that is not one names no release.
        }

        return "";
    }

    #endregion

    #region Tools

    private static Assembly? Loaded(string name)
    {
        return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => string.Equals(assembly.GetName().Name, name, StringComparison.Ordinal));
    }

    private static string VersionOf(Assembly assembly)
    {
        return assembly.GetName().Version?.ToString(3) ?? "";
    }

    private static string AssetRelease(Assembly render)
    {
        try
        {
            var folder = Path.GetDirectoryName(render.Location);
            var manifest = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, MANIFEST);
            return manifest != null && File.Exists(manifest) ? AssetRelease(File.ReadAllText(manifest)) : "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return "";
        }
    }

    #endregion
}
