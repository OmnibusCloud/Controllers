namespace OutWit.Controller.Render.Utils;

/// <summary>
/// The part of the validation script of <c>Render.ValidateBlend</c> that walks the drivers of a scene and says which of them
/// Blender may evaluate too early: one that reads a custom property of its own data block which another driver sets. Blender does
/// not always set the property first. The reader then takes the value of the frame before, so what it moves stands in its old
/// place in that frame, in some renders and not in others.
/// <para>
/// It is a warning, never an issue: most frames are right, and a still is as its author saw it. Blender waits for a driven
/// property of another data block, so that is safe to read, and so is a property that nothing drives (a seed, for one).
/// </para>
/// </summary>
internal static class BlenderValidationDriversScript
{
    #region Constants

    /// <summary>The words every one of these warnings has.</summary>
    public const string SUBJECT = "drivers of the same data block";

    /// <summary>The most warnings: a rig with a chain in every bone says it once too often otherwise.</summary>
    private const int MOST = 10;

    /// <summary>
    /// The <c>bpy.data</c> collections whose data blocks can carry drivers. A data block's embedded node
    /// tree (a material's, a world's, a light's) is searched with it.
    /// </summary>
    private static readonly string[] OWNER_COLLECTIONS =
    [
        "objects", "meshes", "curves", "metaballs", "lattices", "armatures", "cameras", "lights", "lightprobes",
        "speakers", "materials", "textures", "images", "node_groups", "worlds", "scenes", "shape_keys",
        "particles", "grease_pencils", "grease_pencils_v3", "hair_curves", "pointclouds", "volumes",
        "movieclips", "masks", "cache_files", "linestyles", "collections", "palettes"
    ];

    #endregion

    #region Functions

    /// <summary>
    /// The Python lines. They run after the dependency checks of the validation script, which define <c>warnings</c> and
    /// <c>add_unique</c>, and before the inventory, which walks the drivers with them.
    /// </summary>
    /// <returns>The script lines.</returns>
    public static IReadOnlyList<string> BuildScript()
    {
        var collections = "[" + string.Join(", ", OWNER_COLLECTIONS.Select(BlenderRenderArgsBuilder.ToPythonStringLiteral)) + "]";

        return
        [
            "def _outwit_drivers():",
            $"    for collection_name in {collections}:",
            "        for owner in list(getattr(bpy.data, collection_name, None) or []):",
            "            places = [(owner, '')]",
            "            try:",
            "                tree = getattr(owner, 'node_tree', None)",
            "            except Exception:",
            "                tree = None",
            "            if tree is not None and bool(getattr(tree, 'is_embedded_data', False)):",
            "                places.append((tree, '.node_tree'))",
            "            for target, suffix in places:",
            "                for fcurve in getattr(getattr(target, 'animation_data', None), 'drivers', None) or []:",
            "                    if getattr(fcurve, 'driver', None) is not None:",
            "                        yield collection_name + '[' + json.dumps(owner.name, ensure_ascii=False) + ']' + suffix, target, fcurve",
            // ["place"] and ["place"][1] are one property; what ends otherwise (location, a bone's rotation) is none of somebody's own.
            "def _outwit_custom_property(path):",
            "    path = re.sub(r'\\[\\d+\\]$', '', path)",
            "    return path if path.endswith('\"]') else None",
            "def _outwit_early_drivers():",
            "    drivers = [item for item in _outwit_drivers() if not bool(getattr(item[2], 'mute', False))]",
            "    driven = {}",
            "    for place, target, fcurve in drivers:",
            "        name = _outwit_custom_property(fcurve.data_path)",
            "        if name is not None:",
            "            driven[(target.as_pointer(), name)] = place + ('' if name.startswith('[') else '.') + name",
            "    read = set()",
            "    for place, target, fcurve in (drivers if driven else []):",
            "        for variable in fcurve.driver.variables:",
            "            for source in variable.targets:",
            "                kind = str(variable.type)",
            "                block = source.id if kind == 'SINGLE_PROP' else None",
            "                if kind == 'CONTEXT_PROP' and str(getattr(source, 'context_property', '')) == 'ACTIVE_SCENE':",
            "                    block = bpy.context.scene",
            "                name = _outwit_custom_property(source.data_path) if block is not None else None",
            "                if name is not None and block.as_pointer() == target.as_pointer() and (block.as_pointer(), name) in driven:",
            "                    read.add(driven[(block.as_pointer(), name)])",
            $"    for property_name in sorted(read)[:{MOST}]:",
            $"        add_unique(warnings, f\"Custom property {{property_name}} is set by a driver and read by other {SUBJECT}: Blender may read it before it is set, so in some renders a frame shows the value of the frame before. Keep the value on another object, such as an empty, and read it from there.\")",
            "try:",
            "    _outwit_early_drivers()",
            "except Exception as _outwit_driver_error:",
            $"    add_unique(warnings, 'Which custom properties are set and read by {SUBJECT} could not be found out (' + type(_outwit_driver_error).__name__ + ').')"
        ];
    }

    #endregion
}
