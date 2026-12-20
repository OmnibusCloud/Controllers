namespace OutWit.Controller.Render.Utils;

/// <summary>
/// The part of the validation script of <c>Render.ValidateBlend</c> that says what object index labels
/// (<c>Render.FrameBatch.Annotated</c>) do not follow in a scene. Cycles writes the object index from the first sample
/// of a pixel alone. That sample goes through the pixel's middle, which makes the masks of a sharp, opaque scene exact,
/// but the point of the lens, the moment of the shutter and whether a half-transparent surface is hit are drawn by
/// chance, for every pixel anew. And every copy of one object (an instanced collection, Geometry Nodes, particles,
/// instancing on vertices or faces) carries that object's index, so all of them are one label.
/// <para>
/// All of it is a warning, never an issue: the scene renders as its author set it. A scene without a non-zero
/// <c>pass_index</c> has no labels and hears nothing of it. An object that is rendered only as a copy, from a
/// collection that is not linked to the scene, is in no list of the scene's objects; when it carries an index, the
/// script leaves it in <see cref="SOURCES_VARIABLE"/> for the inventory.
/// </para>
/// </summary>
internal static class BlenderValidationLabelsScript
{
    #region Constants

    /// <summary>The Python variable with the labelled objects that render only as copies, as entries of the inventory.</summary>
    public const string SOURCES_VARIABLE = "_outwit_label_sources";

    /// <summary>The words every one of these warnings has.</summary>
    public const string SUBJECT = "object index labels";

    /// <summary>The most warnings of one kind: a garden of half-transparent plants says it once too often otherwise.</summary>
    private const int MOST_OF_A_KIND = 10;

    /// <summary>The most copies looked at: enough to see that there are any, without walking a forest.</summary>
    private const int MOST_COPIES = 200_000;

    #endregion

    #region Functions

    /// <summary>
    /// The Python lines. They run after the dependency checks of the validation script, which define <c>warnings</c> and
    /// <c>add_unique</c>, and before the inventory.
    /// </summary>
    /// <returns>The script lines.</returns>
    public static IReadOnlyList<string> BuildScript()
    {
        return
        [
            $"{SOURCES_VARIABLE} = []",
            "def _outwit_half_transparent(tree, seen):",
            "    for node in (tree.nodes if tree is not None else []):",
            "        if bool(getattr(node, 'mute', False)) or not any(output.is_linked for output in node.outputs):",
            "            continue",
            "        if node.type == 'GROUP':",
            "            group = getattr(node, 'node_tree', None)",
            "            if group is not None and group.as_pointer() not in seen:",
            "                seen.add(group.as_pointer())",
            "                if _outwit_half_transparent(group, seen):",
            "                    return True",
            "            continue",
            "        if node.type == 'BSDF_TRANSPARENT':",
            "            return True",
            "        alpha = node.inputs.get('Alpha') if node.type == 'BSDF_PRINCIPLED' else None",
            "        if alpha is not None and (alpha.is_linked or 0.0 < float(alpha.default_value) < 1.0):",
            "            return True",
            "    return False",
            "def _outwit_copies():",
            "    copies, shown, made_of_itself, sources = {}, set(), set(), {}",
            "    for number, item in enumerate(bpy.context.evaluated_depsgraph_get().object_instances):",
            $"        if number >= {MOST_COPIES}:",
            "            break",
            "        if item.object is None:",
            "            continue",
            "        source = item.object.original",
            "        key = source.as_pointer()",
            "        if not item.is_instance:",
            "            if item.show_self and not source.hide_render:",
            "                shown.add(key)",
            "                sources[key] = source",
            "            continue",
            "        maker = item.parent.original if item.parent is not None else None",
            "        if maker is not None and maker.hide_render:",
            "            continue",
            "        if maker is not None and maker.as_pointer() == key:",
            "            made_of_itself.add(key)",
            "        copies[key] = copies.get(key, 0) + 1",
            "        sources[key] = source",
            "    return [(sources[key], copies.get(key, 0) + (1 if key in shown and key not in made_of_itself else 0)) for key in sources]",
            "def _outwit_label_warnings():",
            "    if not any(int(obj.pass_index) != 0 for obj in bpy.data.objects):",
            "        return",
            "    scene = bpy.context.scene",
            "    cameras = [scene.camera] + [marker.camera for marker in scene.timeline_markers]",
            "    cameras = {camera.name: camera for camera in cameras if camera is not None and camera.type == 'CAMERA'}",
            $"    for camera in [cameras[name] for name in sorted(cameras) if cameras[name].data.dof.use_dof][:{MOST_OF_A_KIND}]:",
            $"        add_unique(warnings, f\"Camera '{{camera.name}}' has depth of field: {SUBJECT} follow one random ray through the lens, so the mask of whatever is out of focus is scattered pixels.\")",
            "    if scene.render.use_motion_blur:",
            $"        add_unique(warnings, 'The scene has motion blur: {SUBJECT} follow one random moment of the shutter, so the mask of whatever moves is scattered pixels.')",
            "    rendered = _outwit_copies()",
            "    listed = set(obj.as_pointer() for obj in scene.objects)",
            "    met = set(source.as_pointer() for source, count in rendered)",
            "    rendered += [(obj, 1) for obj in scene.objects if not obj.hide_render and obj.as_pointer() not in met]",
            "    copied = sorted([source for source, count in rendered if count > 1 and int(source.pass_index) != 0], key=lambda item: item.name)",
            $"    for source in copied[:{MOST_OF_A_KIND}]:",
            $"        add_unique(warnings, f\"Object '{{source.name}}' is rendered as several copies: in {SUBJECT} every copy carries its pass index, so all of them are one label with one mask and one box.\")",
            "    for source, count in rendered:",
            "        if int(source.pass_index) != 0 and source.as_pointer() not in listed:",
            $"            {SOURCES_VARIABLE}.append({{'name': source.name, 'type': str(source.type), 'passIndex': int(source.pass_index), 'hideRender': False}})",
            "    materials = {}",
            "    for source, count in rendered:",
            "        for slot in source.material_slots:",
            "            if slot.material is not None:",
            "                materials[slot.material.name] = slot.material",
            "    veils = [materials[name] for name in sorted(materials) if _outwit_half_transparent(getattr(materials[name], 'node_tree', None), set())]",
            $"    for material in veils[:{MOST_OF_A_KIND}]:",
            $"        add_unique(warnings, f\"Material '{{material.name}}' can be half-transparent: where it is neither opaque nor fully transparent, {SUBJECT} show it or what is behind it by chance, so both masks are scattered pixels there.\")",
            "try:",
            "    _outwit_label_warnings()",
            "except Exception as _outwit_label_error:",
            $"    add_unique(warnings, 'What {SUBJECT} do not follow in this scene could not be read (' + type(_outwit_label_error).__name__ + ').')"
        ];
    }

    #endregion
}
