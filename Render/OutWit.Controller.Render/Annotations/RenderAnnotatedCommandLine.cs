using System.Text;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// The command line of <c>Render.FrameBatch.Annotated</c>: the persistent batch <c>Render.FrameBatch</c>
/// renders a chunk with (the scene loaded once, <c>-s/-e/-a</c>, <c>--disable-autoexec</c>, every stamp off
/// in a script of its own first), with what the labels need pinned in its configuration script:
/// <list type="bullet">
/// <item>Cycles, on the device every Cycles batch of the controller takes
/// (<see cref="BlenderRenderArgsBuilder.BuildDeviceConfigurationPython"/>): the node's GPU when it has one, else
/// the CPU, or the device the fallback ladder asks for;</item>
/// <item>a multilayer EXR, half float, ZIP, with the object index pass on every view layer;</item>
/// <item>Cycles' denoiser set explicitly to the task's <see cref="RenderOptionsData.Denoise"/>, either way;</item>
/// <item>the dither 0, so the PNG holds the render's own values;</item>
/// <item>every sample from the first one on (<see cref="BuildSamplingPython"/>): no subset of them, no time limit, and
/// the scene's number, not a view layer's;</item>
/// <item>exactly one rendered view layer, else Blender ends before it renders;</item>
/// <item>the beauty pass written as an 8-bit RGB PNG by the compositor's File Output node in the same
/// process, from the same render (Blender 5.1: the node's item is created first; no Group Output, which
/// would add a part to the EXR).</item>
/// </list>
/// The script verifies what it set and ends Blender, printing <see cref="REFUSED_MARKER"/> and what did not
/// hold, before anything renders. It names no path: the PNG folder is <c>png/</c> beside the <c>-o</c> base.
/// </summary>
internal static class RenderAnnotatedCommandLine
{
    #region Constants

    /// <summary>
    /// Printed before Blender is ended because the configuration did not hold: what did not, comma-separated.
    /// </summary>
    public const string REFUSED_MARKER = "OUTWIT_ANNOTATED_REFUSED=";

    /// <summary>
    /// The refusal of a scene that renders more than one view layer, or none.
    /// </summary>
    public const string REFUSED_LAYERS = "layers";

    /// <summary>
    /// The refusal of a scene whose Cycles device is not the one the script selected: the device's failure, not
    /// the scene's.
    /// </summary>
    public const string REFUSED_DEVICE = "device";

    /// <summary>
    /// Printed before the render: the resolution of the frames, <c>&lt;width&gt;x&lt;height&gt;</c>.
    /// </summary>
    public const string SIZE_MARKER = "OUTWIT_ANNOTATED_SIZE=";

    /// <summary>
    /// Printed before the render: Blender's version string.
    /// </summary>
    public const string BLENDER_MARKER = "OUTWIT_ANNOTATED_BLENDER=";

    /// <summary>
    /// The exit code Blender ends with after <see cref="REFUSED_MARKER"/>.
    /// </summary>
    public const int REFUSED_EXIT_CODE = 4;

    /// <summary>
    /// The folder of the PNGs, beside the <c>-o</c> base.
    /// </summary>
    public const string PNG_FOLDER = "png";

    /// <summary>
    /// What the File Output node's file names start with: its file name and its item's name.
    /// </summary>
    public const string PNG_PREFIX = "png_Image";

    #endregion

    #region Functions

    /// <summary>
    /// The options the render runs with: the task's, with Cycles, the multilayer EXR at half float and the
    /// object index pinned.
    /// </summary>
    /// <param name="task">The task's options.</param>
    /// <returns>A copy with the pins.</returns>
    public static RenderOptionsData PinOptions(RenderOptionsData task)
    {
        var options = (RenderOptionsData)task.Clone();
        options.Engine = RenderEngine.Cycles;
        options.Format = RenderFormat.EXRMultiLayer;
        options.ColorDepth = RenderColorDepth.Default;
        options.PassObjectIndex = true;
        return options;
    }

    /// <summary>
    /// The command line of a chunk.
    /// </summary>
    /// <param name="blendFilePath">The scene.</param>
    /// <param name="startFrame">The first frame.</param>
    /// <param name="endFrame">The last frame.</param>
    /// <param name="outputBase">The <c>-o</c> base of the EXRs; the PNGs go to <see cref="PNG_FOLDER"/> beside it.</param>
    /// <param name="options">The task's options; <see cref="PinOptions"/> is applied.</param>
    /// <param name="forcedDevice">The device the fallback ladder asks for; null to probe, as the first attempt does.</param>
    /// <returns>The command line.</returns>
    public static string Build(
        string blendFilePath, int startFrame, int endFrame, string outputBase, RenderOptionsData options, RenderDevice? forcedDevice)
    {
        var pinned = PinOptions(options);
        var args = new StringBuilder();
        args.Append(BlenderRenderArgsBuilder.BuildBackgroundArgs(blendFilePath));
        args.Append($" -E {BlenderRenderArgsBuilder.GetBlenderEngineArgument(RenderEngine.Cycles)}");
        args.Append($" -o \"{outputBase}\"");
        args.Append($" -F {BlenderRenderArgsBuilder.FormatToBlenderArg(RenderFormat.EXRMultiLayer)}");
        BlenderFrameCommandLine.AppendStampSuppression(args);
        args.Append(' ');
        args.Append(BlenderRenderArgsBuilder.BuildPythonExecArgument(BuildConfigurationPython(pinned, forcedDevice)));

        // -s/-e/-a after the configuration, so the range renders the configured scene.
        args.Append($" -s {startFrame} -e {endFrame} -a");
        return args.ToString();
    }

    /// <summary>
    /// The configuration script, run after the stamp suppression and before the render.
    /// </summary>
    /// <param name="options">The options, pinned (<see cref="PinOptions"/>).</param>
    /// <param name="forcedDevice">The Cycles device to force; null to probe.</param>
    /// <returns>The script's lines: no double quote and no path in any.</returns>
    public static IReadOnlyList<string> BuildConfigurationPython(RenderOptionsData options, RenderDevice? forcedDevice)
    {
        var denoise = options.Denoise ? "True" : "False";
        var lines = new List<string>
        {
            "import bpy, os, sys",
            "scene = bpy.context.scene",
            "_outwit_refused = []"
        };

        // The device of every Cycles batch: the same probe, the same markers. A forced CPU selects no backend.
        lines.AddRange(BlenderRenderArgsBuilder.BuildDeviceConfigurationPython(RenderEngine.Cycles, forcedDevice));
        lines.Add(forcedDevice == RenderDevice.CPU
            ? "_outwit_device = 'CPU'"
            : "_outwit_device = 'CPU' if selected_backend == 'CPU' else 'GPU'");

        lines.AddRange(BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(options));
        lines.AddRange(BlenderRenderArgsBuilder.BuildViewLayerRecoveryPython());

        if (options.Samples > 0)
            lines.Add($"scene.cycles.samples = {options.Samples}");

        lines.AddRange(BuildSamplingPython());
        lines.Add($"scene.cycles.use_denoising = {denoise}");

        if (options.ResolutionX > 0)
            lines.Add($"scene.render.resolution_x = {options.ResolutionX}");

        if (options.ResolutionY > 0)
            lines.Add($"scene.render.resolution_y = {options.ResolutionY}");

        if (options.ResolutionX > 0 || options.ResolutionY > 0)
            lines.Add("scene.render.resolution_percentage = 100");

        lines.AddRange(
        [
            "scene.render.use_border = False",
            "scene.render.use_crop_to_border = False",
            "scene.frame_step = 1",
            "scene.render.dither_intensity = 0.0",
            "_outwit_layers = [layer for layer in scene.view_layers if getattr(layer, 'use', True)]",
            "if len(_outwit_layers) != 1:",
            $"    print('{REFUSED_MARKER}{REFUSED_LAYERS}')",
            "    sys.stdout.flush()",
            $"    os._exit({REFUSED_EXIT_CODE})",
            "_outwit_layer = _outwit_layers[0]"
        ]);

        lines.AddRange(BuildPngOutputPython());

        lines.AddRange(
        [
            "_outwit_settings = scene.render.image_settings",
            "_outwit_checks = [",
            "    ('engine', scene.render.engine == 'CYCLES'),",
            $"    ('{REFUSED_DEVICE}', scene.cycles.device == _outwit_device),",
            $"    ('format', _outwit_settings.file_format == '{BlenderRenderArgsBuilder.MULTI_LAYER_FILE_FORMAT}'),",
            $"    ('codec', _outwit_settings.exr_codec == '{BlenderRenderArgsBuilder.MULTI_LAYER_CODEC}'),",
            "    ('depth', _outwit_settings.color_depth == '16'),",
            "    ('index', bool(getattr(_outwit_layer, 'use_pass_object_index', False))),",
            $"    ('denoise', bool(scene.cycles.use_denoising) == {denoise}),",
            "    ('dither', scene.render.dither_intensity == 0.0),",
            "    ('sampling', not bool(getattr(scene.cycles, 'use_sample_subset', False)) and float(getattr(scene.cycles, 'time_limit', 0.0)) == 0.0",
            "        and str(getattr(scene.cycles, 'use_layer_samples', 'IGNORE')) == 'IGNORE'),",
            "    ('png', _outwit_png_linked)]",
            "_outwit_refused.extend(name for name, held in _outwit_checks if not held)",
            "if len(_outwit_refused) > 0:",
            $"    print('{REFUSED_MARKER}' + ','.join(_outwit_refused))",
            "    sys.stdout.flush()",
            $"    os._exit({REFUSED_EXIT_CODE})",
            "_outwit_width = (scene.render.resolution_x * scene.render.resolution_percentage) // 100",
            "_outwit_height = (scene.render.resolution_y * scene.render.resolution_percentage) // 100",
            $"print('{SIZE_MARKER}' + str(_outwit_width) + 'x' + str(_outwit_height))",
            $"print('{BLENDER_MARKER}' + bpy.app.version_string)",
            "sys.stdout.flush()"
        ]);

        return lines;
    }

    /// <summary>
    /// The scene's sampling settings that would change what a frame is without a word in its row. Cycles writes the
    /// object index with the first sample alone: a subset that starts later leaves every label empty. A time limit
    /// gives a slower machine a noisier image. A view layer may carry a number of samples of its own, beside the one
    /// <c>Render.ValidateBlend</c> reports and the task names.
    /// </summary>
    /// <returns>The script lines.</returns>
    public static IReadOnlyList<string> BuildSamplingPython()
    {
        return
        [
            "for _outwit_name, _outwit_value in (('use_sample_subset', False), ('time_limit', 0.0), ('use_layer_samples', 'IGNORE')):",
            "    if hasattr(scene.cycles, _outwit_name):",
            "        setattr(scene.cycles, _outwit_name, _outwit_value)"
        ];
    }

    /// <summary>
    /// The compositor of the PNG: the rendered layer's Image to a File Output node writing an 8-bit RGB PNG
    /// a frame into <see cref="PNG_FOLDER"/> beside the <c>-o</c> base. Sets <c>_outwit_png_linked</c>.
    /// </summary>
    /// <returns>The script lines.</returns>
    public static IReadOnlyList<string> BuildPngOutputPython()
    {
        return
        [
            $"_outwit_png_dir = os.path.join(os.path.dirname(bpy.path.abspath(scene.render.filepath)), '{PNG_FOLDER}', '')",
            "_outwit_png_linked = False",
            "try:",
            "    if hasattr(scene, 'compositing_node_group'):",
            "        _outwit_tree = bpy.data.node_groups.new('OutWitAnnotated', 'CompositorNodeTree')",
            "        scene.compositing_node_group = _outwit_tree",
            "    else:",
            "        scene.use_nodes = True",
            "        _outwit_tree = scene.node_tree",
            "        for _outwit_node in list(_outwit_tree.nodes):",
            "            _outwit_tree.nodes.remove(_outwit_node)",
            "    scene.render.use_compositing = True",
            "    _outwit_source = _outwit_tree.nodes.new('CompositorNodeRLayers')",
            "    _outwit_source.scene = scene",
            "    _outwit_source.layer = _outwit_layer.name",
            "    _outwit_output = _outwit_tree.nodes.new('CompositorNodeOutputFile')",
            "    if hasattr(_outwit_output, 'directory'):",
            "        _outwit_output.directory = _outwit_png_dir",
            "        _outwit_output.file_name = 'png_'",
            "    else:",
            "        _outwit_output.base_path = os.path.join(_outwit_png_dir, 'png_')",
            "    _outwit_format = _outwit_output.format",
            "    if hasattr(_outwit_format, 'media_type'):",
            "        _outwit_format.media_type = 'IMAGE'",
            "    _outwit_format.file_format = 'PNG'",
            "    _outwit_format.color_mode = 'RGB'",
            "    _outwit_format.color_depth = '8'",
            "    _outwit_format.compression = 15",
            "    _outwit_items = getattr(_outwit_output, 'file_output_items', None)",
            "    if _outwit_items is not None:",
            "        if len(_outwit_items) == 0:",
            "            _outwit_items.new('RGBA', 'Image')",
            "    elif len(_outwit_output.file_slots) == 0:",
            "        _outwit_output.file_slots.new('Image')",
            "    _outwit_inputs = [socket for socket in _outwit_output.inputs if socket.bl_idname != 'NodeSocketVirtual']",
            "    _outwit_images = [socket for socket in _outwit_source.outputs if socket.name == 'Image']",
            "    _outwit_tree.links.new(_outwit_images[0], _outwit_inputs[0])",
            "    _outwit_png_linked = bool(_outwit_inputs[0].is_linked) and len(_outwit_inputs) == 1",
            "except Exception:",
            "    _outwit_png_linked = False"
        ];
    }

    #endregion
}
