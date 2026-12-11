using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// The preflight of a run as one pure function of the template's inventory (what
/// <c>Render.ValidateBlend</c> reports), the manifest and the options: the rules of the template, the
/// manifest held to the template, the options held to their ranges, and the counts. Nothing renders and
/// nothing is named: objects are counted by <c>pass_index</c>.
/// <para>
/// The scene's settings, which a Render from 1.24.0 on reports, resolve what the options leave to the
/// scene: its resolution (with its percentage, as Blender renders it) and its Cycles samples, each held to
/// the options' ranges; and a frame range that leaves the scene's is a warning. An inventory without them
/// (a Render before) leaves the resolution and the samples at 0, the scene's, unknown: the bound of the
/// bytes then takes a frame at the most it may have.
/// </para>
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

        if (given is { ResolutionX: 0, ResolutionY: 0 } && SceneResolution(inventory) is { } scene)
        {
            resolved.ResolutionX = scene.Width;
            resolved.ResolutionY = scene.Height;
            if (scene.Width < 1 || scene.Height < 1 || (long)scene.Width * scene.Height > VisionOptionsRules.MAX_PIXELS)
                refusals.Add(VisionRefusalData.Of(VisionPreflightWords.RESOLUTION,
                    $"the scene renders {scene.Width}x{scene.Height} pixels, not 1 to {VisionOptionsRules.MAX_PIXELS}: set 'resolutionX' and 'resolutionY'"));
        }

        if (given.Samples == 0 && inventory.CyclesSamples is { } samples)
        {
            resolved.Samples = samples;
            if (samples is < 1 or > VisionOptionsRules.MAX_SAMPLES)
                refusals.Add(VisionRefusalData.Of(VisionPreflightWords.SAMPLES, $"the scene's {samples} samples are not between 1 and {VisionOptionsRules.MAX_SAMPLES}: set 'samples'"));
        }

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

        if (inventory is { FrameStart: { } start, FrameEnd: { } end } && VisionOptionsRules.Frames(resolved) > 0 && (resolved.FirstFrame < start || resolved.LastFrame > end))
            warnings.Add(VisionRefusalData.Of(VisionPreflightWords.FRAMES_OUTSIDE_SCENE,
                $"frames {resolved.FirstFrame} to {resolved.LastFrame} leave the scene's range {start} to {end}: a rig may not hold past the range it was built for"));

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

    /// <summary>
    /// The size a render at the scene's own resolution has, as Blender renders it: the resolution times its
    /// percentage, divided by 100 and rounded down, on each side.
    /// </summary>
    /// <param name="inventory">The template's inventory, as <c>Render.ValidateBlend</c> reports it.</param>
    /// <returns>The width and the height; null when the inventory does not say the resolution and its percentage (a Render before 1.24.0, or a scene that could not be read).</returns>
    /// <exception cref="ArgumentNullException">There is no inventory.</exception>
    public static (int Width, int Height)? SceneResolution(RenderValidateBlendData inventory)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        if (inventory is not { ResolutionX: { } x, ResolutionY: { } y, ResolutionPercentage: { } percentage })
            return null;

        return ((int)Math.Clamp((long)x * percentage / 100, int.MinValue, int.MaxValue), (int)Math.Clamp((long)y * percentage / 100, int.MinValue, int.MaxValue));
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
