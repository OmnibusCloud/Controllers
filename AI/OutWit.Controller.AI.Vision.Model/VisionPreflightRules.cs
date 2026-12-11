using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// The preflight of a run as one pure function of the template's inventory (what
/// <c>Render.ValidateBlend</c> reports), the manifest and the options: the rules of the template, the
/// manifest held to the template, the options held to their ranges, and the counts. Nothing renders and
/// nothing is named: objects are counted by <c>pass_index</c>.
/// </summary>
public static class VisionPreflightRules
{
    #region Constants

    /// <summary>The engine Vision renders with, as Blender names it.</summary>
    public const string CYCLES = "CYCLES";

    #endregion

    #region Functions

    /// <summary>
    /// The preflight of a run.
    /// </summary>
    /// <param name="inventory">The template's inventory, as <c>Render.ValidateBlend</c> reports it.</param>
    /// <param name="manifest">The manifest as <see cref="VisionManifestReader"/> read it.</param>
    /// <param name="options">The options as given; null for none (every option at its default).</param>
    /// <param name="preview">Whether the run is a preview.</param>
    /// <returns>The preflight.</returns>
    /// <exception cref="ArgumentNullException">There is no inventory or no manifest reading.</exception>
    public static VisionPreflightData Evaluate(RenderValidateBlendData inventory, VisionManifestReading manifest, VisionOptionsData? options, bool preview = false)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(manifest);

        var given = options ?? new VisionOptionsData();
        var resolved = VisionOptionsRules.Resolve(given, preview);
        var refusals = new List<VisionRefusalData>();
        var warnings = new List<VisionRefusalData>();

        if (!string.Equals(inventory.SceneEngine, CYCLES, StringComparison.Ordinal))
            refusals.Add(VisionRefusalData.Of(VisionPreflightWords.ENGINE_NOT_CYCLES, "the scene's engine is not Cycles: Vision renders labels with Cycles only"));

        if (inventory.RenderedViewLayers.Count != 1)
            refusals.Add(VisionRefusalData.Of(VisionPreflightWords.VIEW_LAYERS, $"the scene renders {inventory.RenderedViewLayers.Count} view layers, not one"));

        if (inventory.ScriptedDrivers.Count > 0)
            refusals.Add(VisionRefusalData.Of(VisionPreflightWords.SCRIPTED_DRIVER, $"{inventory.ScriptedDrivers.Count} driver(s) are not simple expressions"));

        var labelled = inventory.Objects.Where(item => item.PassIndex != 0).ToList();
        var entries = labelled.GroupBy(item => item.PassIndex).OrderBy(group => group.Key)
            .Select(group => new VisionInventoryEntryData { PassIndex = group.Key, Objects = group.Count(), Hidden = group.Count(item => item.HideRender) })
            .ToList();
        foreach (var entry in entries.Where(entry => entry.Objects - entry.Hidden > 1))
            warnings.Add(VisionRefusalData.Of(VisionPreflightWords.INDEX_SHARED, $"{entry.Objects - entry.Hidden} rendered objects carry pass_index {entry.PassIndex}: they are labelled as one instance"));

        var preflight = new VisionPreflightData
        {
            Engine = inventory.SceneEngine ?? "",
            ViewLayers = [.. inventory.RenderedViewLayers],
            Inventory = entries,
            ScriptedDrivers = [.. inventory.ScriptedDrivers],
            Options = resolved
        };

        if (manifest.Manifest is not { } map)
        {
            preflight.ManifestWord = manifest.Word ?? "";
            refusals.Add(VisionRefusalData.Of(VisionPreflightWords.MANIFEST_INVALID, $"the manifest is not a {VisionDocumentWords.MANIFEST}: {manifest.Word}"));
        }
        else
        {
            var listed = map.Instances.Select(instance => instance.PassIndex).ToHashSet();
            var carried = entries.Select(entry => entry.PassIndex).ToHashSet();
            preflight.Categories = map.Categories.Count;
            preflight.Instances = map.Instances.Count;
            preflight.IndicesUnmapped = [.. carried.Where(value => !listed.Contains(value)).Order()];
            preflight.InstancesUnused = [.. listed.Where(value => !carried.Contains(value)).Order()];
            preflight.CategoriesUnused = [.. map.Categories.Select(category => category.Id).Where(id => map.Instances.All(instance => instance.CategoryId != id)).Order()];

            foreach (var value in preflight.IndicesUnmapped)
                refusals.Add(VisionRefusalData.Of(VisionPreflightWords.INDEX_UNMAPPED, $"pass_index {value} has no instance in the manifest"));
            foreach (var value in preflight.InstancesUnused)
                refusals.Add(VisionRefusalData.Of(VisionPreflightWords.CATEGORY_UNUSED, $"no object carries the manifest's pass_index {value}"));
            foreach (var id in preflight.CategoriesUnused)
                refusals.Add(VisionRefusalData.Of(VisionPreflightWords.CATEGORY_UNUSED, $"no instance of the manifest is of category {id}"));
        }

        refusals.AddRange(VisionOptionsRules.Check(given, preview));

        var order = VisionPreflightWords.REFUSALS;
        preflight.Refusals = [.. refusals.Select((refusal, index) => (refusal, index)).OrderBy(item => IndexOf(order, item.refusal.Code)).ThenBy(item => item.index).Select(item => item.refusal)];
        preflight.Warnings = warnings;
        preflight.Runnable = preflight.Refusals.Count == 0;
        preflight.Frames = VisionOptionsRules.Frames(resolved);
        preflight.Chunks = VisionOptionsRules.Chunks(preflight.Frames, resolved.BatchSize);
        preflight.CopiesExpected = VisionOptionsRules.Copied(preflight.Chunks, resolved.SamplingRate);
        preflight.BytesUpperBound = VisionOptionsRules.BytesUpperBound(resolved);
        return preflight;
    }

    #endregion

    #region Tools

    private static int IndexOf(IReadOnlyList<string> words, string word)
    {
        for (var i = 0; i < words.Count; i++)
        {
            if (words[i] == word)
                return i;
        }

        return words.Count;
    }

    #endregion
}
