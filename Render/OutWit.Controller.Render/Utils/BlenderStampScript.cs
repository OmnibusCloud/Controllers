namespace OutWit.Controller.Render.Utils;

/// <summary>
/// Builds the Blender Python that switches off every metadata field Blender can write into a rendered
/// file, before any render the controller starts. Blender's "stamp" settings live on the scene: with its
/// defaults a file carries the node's local path of the work copy (<c>File</c>), the node's date and the
/// render time, and a scene may also ask for the node's machine name (<c>Hostname</c>) or burn the text
/// into the pixels (<c>use_stamp</c>). A rendered file goes back to whoever submitted the job, so none of
/// that may leave the node.
///
/// The fields are enumerated from Blender's RNA at run time (every boolean <c>use_stamp*</c> property of
/// <c>RenderSettings</c>), not from a list, so a field a later Blender adds is switched off as well. The
/// metadata source is forced back to the scene (<c>metadata_input = 'SCENE'</c>), so no sequencer strip's
/// metadata is copied into the file either.
///
/// Fail-closed: when a field stays on after the switch (a linked, read-only scene), the script prints
/// <see cref="REFUSED_MARKER"/> and ends Blender before it renders, and <see cref="BlenderRunner"/> fails
/// the render instead of writing a file that names the node.
///
/// The lines hold no double quote and no backslash: they travel inside the quoted
/// <c>--python-expr</c> argument of the command line.
/// </summary>
internal static class BlenderStampScript
{
    #region Constants

    /// <summary>Printed when Blender switched every field off: the fields this Blender has.</summary>
    public const string OFF_MARKER = "OUTWIT_RENDER_STAMPS_OFF=";

    /// <summary>Printed before Blender is ended because a field could not be switched off.</summary>
    public const string REFUSED_MARKER = "OUTWIT_RENDER_STAMPS_REFUSED=";

    /// <summary>The exit code Blender ends with after <see cref="REFUSED_MARKER"/>.</summary>
    public const int REFUSED_EXIT_CODE = 3;

    #endregion

    #region Functions

    /// <summary>
    /// The Python lines that switch the metadata fields off on every scene of the open file and verify it:
    /// on the scene that renders, every field and the metadata source; on every other scene (which a
    /// sequencer scene strip may render into the frame), the burnt-in text.
    /// </summary>
    /// <returns>The script lines, to be run before the render starts.</returns>
    public static IReadOnlyList<string> BuildSuppressionPython()
    {
        return
        [
            "import bpy, os, sys",
            "def _outwit_stamp_fields(settings):",
            "    return [p.identifier for p in settings.bl_rna.properties if p.identifier.startswith('use_stamp') and p.type == 'BOOLEAN']",
            "def _outwit_stamps_off(settings):",
            "    for name in _outwit_stamp_fields(settings):",
            "        try:",
            "            setattr(settings, name, False)",
            "        except Exception:",
            "            pass",
            "    try:",
            "        settings.metadata_input = 'SCENE'",
            "    except Exception:",
            "        pass",
            "_outwit_active = bpy.context.scene",
            "_outwit_refused = []",
            "for _outwit_scene in bpy.data.scenes:",
            "    _outwit_stamps_off(_outwit_scene.render)",
            "    _outwit_left = [name for name in _outwit_stamp_fields(_outwit_scene.render) if getattr(_outwit_scene.render, name, False)]",
            "    if _outwit_scene == _outwit_active:",
            "        if getattr(_outwit_scene.render, 'metadata_input', 'SCENE') != 'SCENE':",
            "            _outwit_left.append('metadata_input')",
            "    else:",
            "        _outwit_left = [name for name in _outwit_left if name == 'use_stamp']",
            "    _outwit_refused.extend(_outwit_scene.name + ':' + name for name in _outwit_left)",
            "if len(_outwit_refused) > 0:",
            $"    print('{REFUSED_MARKER}' + ','.join(_outwit_refused))",
            "    sys.stdout.flush()",
            $"    os._exit({REFUSED_EXIT_CODE})",
            $"print('{OFF_MARKER}' + ','.join(_outwit_stamp_fields(_outwit_active.render)))",
            "sys.stdout.flush()"
        ];
    }

    /// <summary>
    /// The message a render fails with when Blender could not switch the fields off.
    /// </summary>
    /// <param name="refusedFields">The <c>scene:field</c> list Blender printed after <see cref="REFUSED_MARKER"/>.</param>
    /// <returns>The failure message.</returns>
    public static string BuildRefusedMessage(string refusedFields)
    {
        return "Blender could not switch off the metadata fields of the scene "
               + $"({refusedFields}); the render was stopped so that no file it writes can name or describe the node. "
               + "A scene linked from a library cannot be changed: make it local, or switch its stamp fields off.";
    }

    #endregion
}
