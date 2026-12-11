using System.Globalization;
using System.Text;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// The command lines of a render: one frame (<c>-f</c>, a tile when the task is one) and the
/// persistent batch of a contiguous frame range (<c>-s/-e/-a</c>, the scene loaded once). Both carry the
/// same per-engine configuration (device, engine id, samples, denoise, format, resolution) and the stamp
/// suppression script before it. Stateless; extracted from <see cref="BlenderRunner"/>.
/// </summary>
internal static class BlenderFrameCommandLine
{
    #region Functions

    /// <summary>
    /// The command line of one frame, or one tile of it.
    /// </summary>
    /// <param name="blendFilePath">The scene.</param>
    /// <param name="frame">The frame.</param>
    /// <param name="outputPath">The <c>-o</c> base; Blender appends the frame number.</param>
    /// <param name="options">The render options.</param>
    /// <param name="task">The task, for a tile's border; null for the whole frame.</param>
    /// <param name="forcedDevice">The Cycles device to force; null to probe.</param>
    /// <returns>The command line.</returns>
    public static string BuildFrameArgs(
        string blendFilePath,
        int frame,
        string outputPath,
        RenderOptionsData options,
        RenderTaskData? task,
        RenderDevice? forcedDevice)
    {
        var args = new StringBuilder();
        args.Append(BlenderRenderArgsBuilder.BuildBackgroundArgs(blendFilePath));
        args.Append($" -E {BlenderRenderArgsBuilder.GetBlenderEngineArgument(options.Engine)}");
        args.Append($" -o \"{outputPath}\"");
        args.Append($" -F {BlenderRenderArgsBuilder.FormatToBlenderArg(options.Format)}");
        AppendStampSuppression(args);

        var pythonLines = new List<string>
        {
            "import bpy",
            "scene = bpy.context.scene"
        };

        pythonLines.AddRange(BlenderRenderArgsBuilder.BuildDeviceConfigurationPython(options.Engine, forcedDevice));
        pythonLines.AddRange(BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(options));
        pythonLines.AddRange(BlenderRenderArgsBuilder.BuildViewLayerRecoveryPython());

        pythonLines.AddRange(BlenderRenderArgsBuilder.BuildEngineConfigurationPython(options));

        if (options.ResolutionX > 0)
            pythonLines.Add($"scene.render.resolution_x = {options.ResolutionX}");

        if (options.ResolutionY > 0)
            pythonLines.Add($"scene.render.resolution_y = {options.ResolutionY}");

        if (options.ResolutionX > 0 || options.ResolutionY > 0)
            pythonLines.Add("scene.render.resolution_percentage = 100");

        if (task != null && !task.IsFullFrame)
        {
            pythonLines.Add("scene.render.use_border = True");
            pythonLines.Add("scene.render.use_crop_to_border = True");
            pythonLines.Add($"scene.render.border_min_x = {task.EffectiveRenderMinX.ToString(CultureInfo.InvariantCulture)}");
            pythonLines.Add($"scene.render.border_max_x = {task.EffectiveRenderMaxX.ToString(CultureInfo.InvariantCulture)}");
            pythonLines.Add($"scene.render.border_min_y = {task.EffectiveRenderMinY.ToString(CultureInfo.InvariantCulture)}");
            pythonLines.Add($"scene.render.border_max_y = {task.EffectiveRenderMaxY.ToString(CultureInfo.InvariantCulture)}");
        }
        else
        {
            pythonLines.Add("scene.render.use_border = False");
            pythonLines.Add("scene.render.use_crop_to_border = False");
        }

        args.Append(' ');
        args.Append(BlenderRenderArgsBuilder.BuildPythonExecArgument(pythonLines));

        args.Append($" -f {frame}");

        return args.ToString();
    }

    /// <summary>
    /// The command line of a persistent batch: a contiguous frame range rendered in one process.
    /// </summary>
    /// <param name="blendFilePath">The scene.</param>
    /// <param name="startFrame">The first frame.</param>
    /// <param name="endFrame">The last frame.</param>
    /// <param name="outputBase">The <c>-o</c> base; Blender appends each frame's number.</param>
    /// <param name="options">The render options.</param>
    /// <param name="forcedDevice">The Cycles device to force; null to probe.</param>
    /// <returns>The command line.</returns>
    public static string BuildFrameRangeArgs(
        string blendFilePath,
        int startFrame,
        int endFrame,
        string outputBase,
        RenderOptionsData options,
        RenderDevice? forcedDevice)
    {
        // Identical per-engine configuration to BuildFrameArgs (the single-frame -f path) — device,
        // engine id, samples/denoise, format, resolution — minus the per-task border (FrameBatch is
        // full-frame), plus a -s/-e/-a animation render over the chunk's contiguous frame range. The
        // animation render is the GUI-free command-line path (macOS-safe) and loads the scene once.
        var args = new StringBuilder();
        args.Append(BlenderRenderArgsBuilder.BuildBackgroundArgs(blendFilePath));
        args.Append($" -E {BlenderRenderArgsBuilder.GetBlenderEngineArgument(options.Engine)}");
        args.Append($" -o \"{outputBase}\"");
        args.Append($" -F {BlenderRenderArgsBuilder.FormatToBlenderArg(options.Format)}");
        AppendStampSuppression(args);

        var pythonLines = new List<string>
        {
            "import bpy",
            "scene = bpy.context.scene"
        };

        pythonLines.AddRange(BlenderRenderArgsBuilder.BuildDeviceConfigurationPython(options.Engine, forcedDevice));
        pythonLines.AddRange(BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(options));
        pythonLines.AddRange(BlenderRenderArgsBuilder.BuildViewLayerRecoveryPython());
        pythonLines.AddRange(BlenderRenderArgsBuilder.BuildEngineConfigurationPython(options));

        if (options.ResolutionX > 0)
            pythonLines.Add($"scene.render.resolution_x = {options.ResolutionX}");

        if (options.ResolutionY > 0)
            pythonLines.Add($"scene.render.resolution_y = {options.ResolutionY}");

        if (options.ResolutionX > 0 || options.ResolutionY > 0)
            pythonLines.Add("scene.render.resolution_percentage = 100");

        // Full-frame chunk: no border. frame_step = 1 so -a renders every frame in [start, end].
        pythonLines.Add("scene.render.use_border = False");
        pythonLines.Add("scene.render.use_crop_to_border = False");
        pythonLines.Add("scene.frame_step = 1");

        args.Append(' ');
        args.Append(BlenderRenderArgsBuilder.BuildPythonExecArgument(pythonLines));

        // -s/-e/-a must come after the config script so the range render uses the configured scene.
        args.Append($" -s {startFrame} -e {endFrame} -a");

        return args.ToString();
    }

    /// <summary>
    /// The <c>-o</c> base of a chunk: one base for the whole chunk in its own folder. Blender's -o
    /// appends the 4-digit frame number per rendered frame ("f_0001.ext"), which is exactly what
    /// <see cref="BlenderRenderedFiles"/> looks for. Frames in a chunk are unique, so this is
    /// collision-free.
    /// </summary>
    /// <param name="outputDir">The chunk's folder.</param>
    /// <returns>The base.</returns>
    public static string ChunkOutputBase(string outputDir)
    {
        return Path.Combine(outputDir, "f_");
    }

    /// <summary>
    /// The metadata fields go off in a script of their own, before the configuration script: Blender
    /// runs each <c>--python-expr</c> on its own, so a failure in the configuration cannot skip them, and
    /// a scene whose fields cannot be switched off ends Blender before anything else is done.
    /// </summary>
    /// <param name="args">The command line being built.</param>
    public static void AppendStampSuppression(StringBuilder args)
    {
        args.Append(' ');
        args.Append(BlenderRenderArgsBuilder.BuildPythonExecArgument(BlenderStampScript.BuildSuppressionPython()));
    }

    #endregion
}
