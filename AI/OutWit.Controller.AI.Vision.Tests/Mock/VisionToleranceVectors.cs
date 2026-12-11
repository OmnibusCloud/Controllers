using System.Text.Json;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// The tolerance vectors Python wrote (<c>Annotations/make_tolerance_pairs.py</c>): pairs of rows and what
/// Render's <c>annotations.compare_rows</c> said of each.
/// </summary>
internal static class VisionToleranceVectors
{
    #region Constants

    /// <summary>The file, under this project's fixtures.</summary>
    public const string FILE = "tolerance-pairs.jsonl";

    #endregion

    #region Functions

    /// <summary>Every pair.</summary>
    /// <returns>The pairs, in the file's order.</returns>
    public static List<VisionTolerancePair> Read()
    {
        var pairs = new List<VisionTolerancePair>();
        foreach (var line in VisionTestPaths.ReadText($"{VisionTestPaths.FIXTURES}/{FILE}").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            pairs.Add(new VisionTolerancePair(root.GetProperty("name").GetString()!, root.GetProperty("a").GetString()!, root.GetProperty("b").GetString()!,
                root.GetProperty("python").Clone()));
        }

        return pairs;
    }

    #endregion
}
