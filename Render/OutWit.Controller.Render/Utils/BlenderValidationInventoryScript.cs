using System.Text.Json;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// The scene inventory of <c>Render.ValidateBlend</c>: the part of the validation script that lists what a
/// host needs to know about the scene that renders before it renders it, and the reading of that part of
/// the payload into <see cref="RenderValidateBlendData"/>:
/// <list type="bullet">
///   <item>the objects of the scene, by name, with their Blender type, <c>pass_index</c> and <c>hide_render</c>, and
///   with them the labelled objects that render only as copies from a collection outside the scene
///   (<see cref="BlenderValidationLabelsScript"/>);</item>
///   <item>the drivers whose expression needs Python (not a simple expression), which render nodes do not run;</item>
///   <item>the view layers that render;</item>
///   <item>the scene's render engine;</item>
///   <item>the scene's frame range and step, its resolution and resolution percentage, and its Cycles samples
///   when its engine is Cycles (null for any other engine).</item>
/// </list>
/// The inventory never fails the validation: if it cannot be read, its fields stay empty (null for the
/// scene's settings) and a warning says so.
/// </summary>
internal static class BlenderValidationInventoryScript
{
    #region Constants

    /// <summary>The Python variable the script leaves the inventory in, merged into the payload.</summary>
    public const string PAYLOAD_VARIABLE = "_outwit_inventory_payload";

    /// <summary>
    /// The <c>bpy.data</c> collections whose data blocks can carry drivers. A data block's embedded node
    /// tree (a material's, a world's, a light's) is searched with it.
    /// </summary>
    private static readonly string[] DRIVER_OWNER_COLLECTIONS =
    [
        "objects", "meshes", "curves", "metaballs", "lattices", "armatures", "cameras", "lights", "lightprobes",
        "speakers", "materials", "textures", "images", "node_groups", "worlds", "scenes", "shape_keys",
        "particles", "grease_pencils", "grease_pencils_v3", "hair_curves", "pointclouds", "volumes",
        "movieclips", "masks", "cache_files", "linestyles", "collections", "palettes"
    ];

    #endregion

    #region Functions

    /// <summary>
    /// The Python lines that compute the inventory into <see cref="PAYLOAD_VARIABLE"/>. They run after the
    /// dependency checks of the validation script, which define <c>warnings</c> and <c>add_unique</c>.
    /// </summary>
    /// <returns>The script lines.</returns>
    public static IReadOnlyList<string> BuildScript()
    {
        var collections = "[" + string.Join(", ", DRIVER_OWNER_COLLECTIONS.Select(BlenderRenderArgsBuilder.ToPythonStringLiteral)) + "]";

        return
        [
            "def _outwit_driver_path(owner, target, collection_name, suffix, fcurve):",
            "    path = collection_name + '[' + json.dumps(owner.name, ensure_ascii=False) + ']' + suffix + '.' + fcurve.data_path",
            "    try:",
            "        value = target.path_resolve(fcurve.data_path)",
            "        is_array = hasattr(value, '__len__') and not isinstance(value, str)",
            "    except Exception:",
            "        is_array = fcurve.array_index > 0",
            "    return path + ('[' + str(fcurve.array_index) + ']' if is_array else '')",
            "def _outwit_scripted_drivers(found, collection_name, owner, target, suffix):",
            "    animation = getattr(target, 'animation_data', None)",
            "    if animation is None:",
            "        return",
            "    for fcurve in getattr(animation, 'drivers', []):",
            "        driver = getattr(fcurve, 'driver', None)",
            "        if driver is None or str(getattr(driver, 'type', '')) != 'SCRIPTED':",
            "            continue",
            "        if bool(getattr(driver, 'is_simple_expression', False)):",
            "            continue",
            "        path = _outwit_driver_path(owner, target, collection_name, suffix, fcurve)",
            "        if path not in found:",
            "            found.append(path)",
            "def _outwit_inventory():",
            "    inventory_scene = bpy.context.scene",
            "    objects = [{'name': obj.name, 'type': str(obj.type), 'passIndex': int(obj.pass_index), 'hideRender': bool(obj.hide_render)} for obj in sorted(inventory_scene.objects, key=lambda item: item.name)]",
            $"    objects = sorted(objects + {BlenderValidationLabelsScript.SOURCES_VARIABLE}, key=lambda item: item['name'])",
            "    layers = [layer.name for layer in inventory_scene.view_layers if bool(getattr(layer, 'use', True))]",
            "    if not layers:",
            "        layers = [layer.name for layer in inventory_scene.view_layers]",
            "    drivers = []",
            $"    for collection_name in {collections}:",
            "        for owner in list(getattr(bpy.data, collection_name, None) or []):",
            "            _outwit_scripted_drivers(drivers, collection_name, owner, owner, '')",
            "            try:",
            "                tree = getattr(owner, 'node_tree', None)",
            "            except Exception:",
            "                tree = None",
            "            if tree is not None and bool(getattr(tree, 'is_embedded_data', False)):",
            "                _outwit_scripted_drivers(drivers, collection_name, owner, tree, '.node_tree')",
            "    settings = inventory_scene.render",
            "    engine = str(settings.engine)",
            "    cycles = getattr(inventory_scene, 'cycles', None) if engine == 'CYCLES' else None",
            "    samples = getattr(cycles, 'samples', None) if cycles is not None else None",
            "    return {'objects': objects, 'scriptedDrivers': sorted(drivers), 'renderedViewLayers': layers, 'sceneEngine': engine,",
            "            'frameStart': int(inventory_scene.frame_start), 'frameEnd': int(inventory_scene.frame_end), 'frameStep': int(inventory_scene.frame_step),",
            "            'resolutionX': int(settings.resolution_x), 'resolutionY': int(settings.resolution_y), 'resolutionPercentage': int(settings.resolution_percentage),",
            "            'cyclesSamples': int(samples) if samples is not None else None}",
            "try:",
            $"    {PAYLOAD_VARIABLE} = _outwit_inventory()",
            "except Exception as _outwit_inventory_error:",
            $"    {PAYLOAD_VARIABLE} = {{}}",
            "    add_unique(warnings, 'The scene inventory could not be read (' + type(_outwit_inventory_error).__name__ + ').')"
        ];
    }

    /// <summary>
    /// Reads the inventory fields of the payload into <paramref name="data"/>. Missing fields leave the
    /// defaults (empty lists, no engine, null scene settings).
    /// </summary>
    /// <param name="root">The payload's root object.</param>
    /// <param name="data">The validation result to fill.</param>
    public static void ReadInventory(JsonElement root, RenderValidateBlendData data)
    {
        if (root.TryGetProperty("objects", out var objects) && objects.ValueKind == JsonValueKind.Array)
        {
            data.Objects = objects.EnumerateArray()
                .Where(me => me.ValueKind == JsonValueKind.Object)
                .Select(ReadObject)
                .ToList();
        }

        data.ScriptedDrivers = ReadStrings(root, "scriptedDrivers");
        data.RenderedViewLayers = ReadStrings(root, "renderedViewLayers");
        data.SceneEngine = root.TryGetProperty("sceneEngine", out var engine) && engine.ValueKind == JsonValueKind.String
            ? engine.GetString()
            : null;
        data.FrameStart = ReadInt(root, "frameStart");
        data.FrameEnd = ReadInt(root, "frameEnd");
        data.FrameStep = ReadInt(root, "frameStep");
        data.ResolutionX = ReadInt(root, "resolutionX");
        data.ResolutionY = ReadInt(root, "resolutionY");
        data.ResolutionPercentage = ReadInt(root, "resolutionPercentage");
        data.CyclesSamples = ReadInt(root, "cyclesSamples");
    }

    #endregion

    #region Tools

    private static RenderObjectPassIndexData ReadObject(JsonElement element)
    {
        return new RenderObjectPassIndexData
        {
            Name = element.TryGetProperty("name", out var name) ? name.GetString() ?? string.Empty : string.Empty,
            Type = element.TryGetProperty("type", out var type) ? type.GetString() ?? string.Empty : string.Empty,
            PassIndex = element.TryGetProperty("passIndex", out var passIndex) && passIndex.TryGetInt32(out var value) ? value : 0,
            HideRender = element.TryGetProperty("hideRender", out var hideRender) && hideRender.ValueKind == JsonValueKind.True
        };
    }

    private static int? ReadInt(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out var number) && number.ValueKind == JsonValueKind.Number && number.TryGetInt32(out var value)
            ? value
            : null;
    }

    private static List<string> ReadStrings(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array)
            return [];

        return array.EnumerateArray()
            .Where(me => me.ValueKind == JsonValueKind.String)
            .Select(me => me.GetString() ?? string.Empty)
            .ToList();
    }

    #endregion
}
