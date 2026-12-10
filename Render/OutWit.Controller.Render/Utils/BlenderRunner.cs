using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// Cross-platform utility for running Blender in headless mode.
/// Resolves Blender binary path relative to the controller module directory.
/// </summary>
public sealed class BlenderRunner
{
    #region Fields

    private const string AVAILABLE_BACKENDS_PREFIX = "OUTWIT_RENDER_AVAILABLE=";

    private const string SELECTED_BACKEND_PREFIX = "OUTWIT_RENDER_BACKEND=";

    private const string SELECTION_MESSAGE_PREFIX = "OUTWIT_RENDER_MESSAGE=";

    private readonly string m_blenderPath;
    private readonly ILogger m_logger;
    private readonly IWitTempStorage m_tempStorage;

    #endregion

    #region Constructors

    /// <summary>
    /// Creates a BlenderRunner that looks for the Blender binary in the specified directory.
    /// </summary>
    /// <param name="blenderDir">Directory containing the Blender installation.</param>
    /// <param name="logger">Logger instance.</param>
    /// <param name="tempStorage">
    /// Temp storage for transient scripts. When null, falls back to the system
    /// temp directory so existing callers (and tests) are unaffected.
    /// </param>
    public BlenderRunner(string blenderDir, ILogger logger, IWitTempStorage? tempStorage = null)
    {
        m_blenderPath = RenderBinaryResolver.ResolveBlenderPath(blenderDir);
        m_logger = logger;
        m_tempStorage = tempStorage ?? new WitTempStorageDefault(Path.GetTempPath());

        if (!File.Exists(m_blenderPath))
            logger.LogWarning("Blender executable not found at {BlenderPath}", m_blenderPath);
        else
            RenderBinaryResolver.EnsureExecutable(m_blenderPath, logger);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Renders a single frame from a .blend file.
    /// </summary>
    /// <param name="blendFilePath">Path to the .blend file.</param>
    /// <param name="frame">Frame number to render.</param>
    /// <param name="outputPath">Output file path (without extension — Blender appends frame number).</param>
    /// <param name="options">Render options.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Path to the rendered image file.</returns>
    /// <exception cref="InvalidOperationException">Thrown if Blender process fails.</exception>
    public async Task<string> RenderFrameAsync(
        string blendFilePath,
        int frame,
        string outputPath,
        RenderOptionsData options,
        CancellationToken cancellationToken = default,
        RenderTaskData? task = null)
    {
        m_logger.LogInformation("Blender render: frame {Frame} from {BlendFile}", frame, blendFilePath);

        var result = await RenderWithDeviceFallbackAsync(
            options.Engine,
            device => RunRenderAttemptAsync(blendFilePath, frame, outputPath, options, task, device, cancellationToken),
            () => DeleteRenderedOutputs(outputPath, frame, options.Format),
            $"render frame {frame}");

        EnsureSuccessfulRender(result);

        var renderedPath = FindRenderedFile(outputPath, frame, options.Format);
        if (renderedPath == null)
            throw new InvalidOperationException(
                $"Blender completed but output file not found for frame {frame} at {outputPath}");

        m_logger.LogInformation("Blender render complete: {OutputPath} ({Size} bytes)",
            renderedPath, new FileInfo(renderedPath).Length);

        return renderedPath;
    }

    /// <summary>
    /// Persistent-batch render: load the .blend ONCE and render a CONTIGUOUS FRAME RANGE in a SINGLE
    /// Blender process via the command-line animation render (<c>-s START -e END -a</c>). This amortises
    /// Blender startup + scene load across the chunk (a large speed-up, and what lets Eevee/Grease Pencil
    /// balance correctly). The CLI render path is GUI-free and therefore macOS-safe — unlike the Python
    /// <c>bpy.ops.render.render(write_still=True)</c> operator, whose file-save crashes headless Blender
    /// on macOS with an NSException. Per-engine configuration (device, engine id, samples, resolution,
    /// format) is identical to the single-frame <see cref="RenderFrameAsync"/> path, so all engines
    /// (Cycles / Eevee / Grease Pencil) behave exactly as they do there. FrameBatch renders FULL frames
    /// only; tiled stills render per-tile via <see cref="RenderFrameAsync"/>. GPU→CPU fallback re-runs
    /// the whole range on CPU, mirroring the single-frame path.
    /// </summary>
    public async Task<IReadOnlyList<RenderBatchFrameResult>> RenderFrameBatchAsync(
        string blendFilePath,
        IReadOnlyList<RenderTaskData> tasks,
        string outputDir,
        RenderOptionsData options,
        CancellationToken cancellationToken = default)
    {
        if (tasks.Count == 0)
            return Array.Empty<RenderBatchFrameResult>();

        // FrameBatch is full-frame only — the CLI animation render cannot vary the border per frame, so
        // tiled chunks must go through the per-tile RenderFrameAsync path (Render.Frame), not here.
        if (tasks.Any(t => !t.IsFullFrame))
            throw new InvalidOperationException(
                "Render.FrameBatch renders full-frame chunks only; tiled tasks must use Render.Frame.");

        var startFrame = tasks.Min(t => t.Frame);
        var endFrame = tasks.Max(t => t.Frame);
        var outputBase = ChunkOutputBase(outputDir);

        m_logger.LogInformation("Blender animation render: {Count} frames ({First}..{Last}) in one process from {BlendFile}",
            tasks.Count, startFrame, endFrame, blendFilePath);

        var result = await RenderWithDeviceFallbackAsync(
            options.Engine,
            device => RunFrameRangeAttemptAsync(blendFilePath, startFrame, endFrame, outputBase, options, device, cancellationToken),
            () =>
            {
                foreach (var task in tasks)
                    DeleteRenderedOutputs(outputBase, task.Frame, options.Format);
            },
            $"animation render {startFrame}..{endFrame}");

        EnsureSuccessfulRender(result);

        var outputs = new List<RenderBatchFrameResult>(tasks.Count);
        foreach (var task in tasks)
        {
            var renderedPath = FindRenderedFile(outputBase, task.Frame, options.Format);
            if (renderedPath == null)
                throw new InvalidOperationException(
                    $"Blender animation render completed but output file not found for frame {task.Frame} in '{outputDir}'.");

            outputs.Add(new RenderBatchFrameResult(task, renderedPath));
        }

        m_logger.LogInformation("Blender animation render complete: {Count} files in {OutputDir}", outputs.Count, outputDir);
        return outputs;
    }

    /// <summary>
    /// Gets the Blender version string.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Version string (e.g., "Blender 4.2.19").</returns>
    public async Task<string> GetVersionAsync(CancellationToken cancellationToken = default)
    {
        var (exitCode, stdout, _) = await RunProcessAsync($"{BlenderRenderArgsBuilder.BuildBackgroundArgs()} --version", cancellationToken, HOST_PROBE_WALL_CLOCK_LIMIT);
        if (exitCode != 0)
            throw new InvalidOperationException("Failed to get Blender version");

        var firstLine = stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return firstLine?.Trim() ?? "Unknown";
    }

    public async Task<(int Width, int Height)> GetSceneResolutionAsync(string blendFilePath, CancellationToken cancellationToken = default)
    {
        const string startMarker = "OUTWIT_SCENE_RESOLUTION_START";
        const string endMarker = "OUTWIT_SCENE_RESOLUTION_END";

        var pythonLines = new List<string>
        {
            "import bpy, json",
            "scene = bpy.context.scene",
            "resolution_x = int(scene.render.resolution_x)",
            "resolution_y = int(scene.render.resolution_y)",
            "resolution_percentage = int(scene.render.resolution_percentage)",
            "payload = {'width': int(round(resolution_x * resolution_percentage / 100.0)), 'height': int(round(resolution_y * resolution_percentage / 100.0))}",
            $"print('{startMarker}')",
            "print(json.dumps(payload))",
            $"print('{endMarker}')"
        };

        var args = $"{BlenderRenderArgsBuilder.BuildBackgroundArgs(blendFilePath)} --python-exit-code 1 {BlenderRenderArgsBuilder.BuildPythonExecArgument(pythonLines)}";
        var (exitCode, stdout, stderr) = await RunProcessAsync(args, cancellationToken, HOST_PROBE_WALL_CLOCK_LIMIT);
        if (exitCode != 0)
            throw new InvalidOperationException($"Failed to read Blender scene resolution: {stderr}");

        var startIndex = stdout.IndexOf(startMarker, StringComparison.Ordinal);
        var endIndex = stdout.IndexOf(endMarker, StringComparison.Ordinal);
        if (startIndex < 0 || endIndex <= startIndex)
            throw new InvalidOperationException("Blender scene resolution probe returned no structured diagnostics payload.");

        var json = stdout.Substring(startIndex + startMarker.Length, endIndex - startIndex - startMarker.Length).Trim();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        return (
            root.GetProperty("width").GetInt32(),
            root.GetProperty("height").GetInt32());
    }

    /// <summary>
    /// Validates that a .blend file can be opened successfully by the local Blender runtime.
    /// </summary>
    /// <param name="blendFilePath">Path to the .blend file to validate.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> when Blender can open the file successfully.</returns>
    public async Task<bool> ValidateBlendAsync(string blendFilePath, CancellationToken cancellationToken = default)
    {
        var validation = await ValidateBlendDetailedAsync(blendFilePath, cancellationToken);
        return validation.IsValid;
    }

    /// <summary>
    /// Validates that a .blend file can be opened successfully and does not require unsupported external simulation/cache state.
    /// </summary>
    /// <param name="blendFilePath">Path to the .blend file to validate.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Detailed validation diagnostics for the scene.</returns>
    public async Task<RenderValidateBlendData> ValidateBlendDetailedAsync(string blendFilePath, CancellationToken cancellationToken = default)
    {
        var pythonLines = BlenderValidationScript.BuildScript(blendFilePath);
        var scriptPath = Path.Combine(m_tempStorage.RootPath, $"outwit_validate_blend_{Guid.NewGuid():N}.py");
        await File.WriteAllLinesAsync(scriptPath, pythonLines, cancellationToken);

        (int exitCode, string stdout, string stderr) validationProcessResult;
        try
        {
            var args = $"{BlenderRenderArgsBuilder.BuildBackgroundArgs(blendFilePath)} --python-exit-code 1 --python \"{scriptPath}\"";
            validationProcessResult = await RunProcessAsync(args, cancellationToken, HOST_PROBE_WALL_CLOCK_LIMIT);
        }
        finally
        {
            try
            {
                File.Delete(scriptPath);
            }
            catch
            {
                // Best effort cleanup.
            }
        }

        var (exitCode, stdout, stderr) = validationProcessResult;
        return BlenderValidationScript.ParseResult(blendFilePath, exitCode, stdout, stderr, m_logger);
    }

    /// <summary>
    /// Bakes the scene's sequential simulation (v1: Mantaflow fluid/gas domains) into a per-frame OpenVDB
    /// cache by running <see cref="BlenderBakeScript"/> against <paramref name="blendFilePath"/>. The blend is
    /// re-saved IN PLACE (baked state + relative cache directory persisted), so on return the file at
    /// <paramref name="blendFilePath"/> is the baked scene and its cache files sit under the (relative) cache
    /// directory next to it. Returns the produced cache manifest (RelativePath + frame per file).
    /// </summary>
    internal async Task<RenderBakeScriptResult> BakeSimulationAsync(
        string blendFilePath,
        int startFrame,
        int endFrame,
        int resolutionMax,
        CancellationToken cancellationToken = default,
        Action<double, string>? progress = null)
    {
        var pythonLines = BlenderBakeScript.BuildScript(startFrame, endFrame, resolutionMax);
        var scriptPath = Path.Combine(m_tempStorage.RootPath, $"outwit_bake_simulation_{Guid.NewGuid():N}.py");
        await File.WriteAllLinesAsync(scriptPath, pythonLines, cancellationToken);

        try
        {
            // Stream stdout only when someone listens: the bake script prints a flushed
            // OUTWIT_BAKE_PROGRESS line per stepped frame, which drives the job's live progress.
            Action<string>? onLine = progress == null
                ? null
                : line =>
                {
                    if (BlenderBakeScript.TryParseProgressLine(line, out var fraction, out var stage))
                        progress(fraction, stage);
                };

            var args = $"{BlenderRenderArgsBuilder.BuildBackgroundArgs(blendFilePath)} --python-exit-code 1 --python \"{scriptPath}\"";
            var (exitCode, stdout, stderr) = await RunProcessAsync(args, cancellationToken, BAKE_WALL_CLOCK_LIMIT, onLine);

            if (exitCode != 0)
            {
                // The fail-fast guards (e.g. a disk-cached rigid body world) print their manifest and
                // exit early — depending on the Blender build that exit can surface as non-zero under
                // --python-exit-code. Prefer their SPECIFIC actionable error over the generic failure.
                var earlyDiskError = ExtractRigidBodyDiskCacheError(stdout);
                if (earlyDiskError != null)
                    throw new InvalidOperationException(earlyDiskError);

                throw new InvalidOperationException(
                    $"Blender bake process failed (exit {exitCode}). stderr tail: {Tail(stderr, 800)}");
            }

            var result = BlenderBakeScript.ParseResult(stdout, m_logger);

            m_logger.LogInformation(
                "Blender bake: {Domains} fluid domain(s) + {PointCaches} point-cache sim(s) baked, {Files} cache file(s){Errors}",
                result.BakedDomains, result.BakedPointCaches, result.Cache.Count,
                result.Errors.Count > 0 ? $"; errors: {string.Join("; ", result.Errors)}" : string.Empty);

            // A save failure is fatal: the bake ran in memory but the uploaded blend would be UNBAKED (the
            // process still exits 0), silently shipping a wrong scene. Surface it as a hard error.
            var saveError = result.Errors.FirstOrDefault(e => e.Contains("save", StringComparison.OrdinalIgnoreCase));
            if (saveError != null)
                throw new InvalidOperationException($"Bake could not persist the baked scene: {saveError}");

            // A disk-cached rigid body world is unfixable here (its files don't travel, and the RNA
            // memory-conversion segfaults Blender on the scene-level cache) — the script fails fast with
            // this marker; fail the bake loudly instead of rendering rest-pose rigid bodies silently.
            var rigidBodyDiskError = result.Errors.FirstOrDefault(e => e.StartsWith("RigidBodyDiskCache:", StringComparison.Ordinal));
            if (rigidBodyDiskError != null)
                throw new InvalidOperationException(rigidBodyDiskError["RigidBodyDiskCache:".Length..].Trim());

            if (!result.BakedAnything)
                m_logger.LogWarning(
                    "Bake produced no baked simulation; rendering the scene as-is (no bakeable sim found, or only static/keyframed content). {Errors}",
                    result.Errors.Count > 0 ? string.Join("; ", result.Errors) : string.Empty);

            return result;
        }
        finally
        {
            try { File.Delete(scriptPath); }
            catch { /* best effort */ }
        }
    }

    /// <summary>
    /// Runs the node render benchmark in a single Blender process: builds a procedural
    /// compute-bound scene, warms up, then times only the render loop (see
    /// <see cref="BlenderBenchmarkScript"/>). The returned timing excludes process spawn,
    /// scene load and GPU-context init, so the rate reflects real render throughput rather
    /// than Blender startup speed.
    /// </summary>
    internal async Task<RenderBenchmarkRunData> RunBenchmarkRenderAsync(
        RenderEngine engine,
        int samples,
        int resolution,
        int gridSize,
        int maxBounces,
        int warmupFrames,
        double targetSeconds,
        int maxFrames,
        CancellationToken cancellationToken = default)
    {
        var pythonLines = BlenderBenchmarkScript.BuildScript(
            engine, samples, resolution, gridSize, maxBounces, warmupFrames, targetSeconds, maxFrames);

        var scriptPath = Path.Combine(m_tempStorage.RootPath, $"outwit_benchmark_{Guid.NewGuid():N}.py");
        await File.WriteAllLinesAsync(scriptPath, pythonLines, cancellationToken);

        try
        {
            var args = $"{BlenderRenderArgsBuilder.BuildBackgroundArgs()} --python-exit-code 1 --python \"{scriptPath}\"";
            var (exitCode, stdout, stderr) = await RunProcessAsync(args, cancellationToken);
            var invocation = ParseInvocationResult(exitCode, stdout, stderr);
            LogInvocationDiagnostics(invocation);

            EnsureSuccessfulRender(invocation);

            var timing = BlenderBenchmarkScript.ParseResult(stdout);
            if (timing == null)
                throw new InvalidOperationException(
                    "Benchmark render completed but produced no timing markers. " +
                    $"stdout tail: {Tail(stdout, 500)}");

            return new RenderBenchmarkRunData
            {
                Engine = engine,
                Samples = samples,
                ResolutionX = resolution,
                ResolutionY = resolution,
                FramesRendered = timing.Value.Frames,
                RenderSeconds = timing.Value.RenderSeconds,
                SelectedRenderBackend = invocation.SelectedRenderBackend,
                RawBackend = ParseMarker(stdout, SELECTED_BACKEND_PREFIX),
                AvailableRenderBackends = ParseAvailableRenderBackends(stdout),
                SelectionMessage = invocation.SelectionMessage,
                UsesGpu = IsGpuBackend(invocation.SelectedRenderBackend)
            };
        }
        finally
        {
            try { File.Delete(scriptPath); }
            catch { /* best effort */ }
        }
    }

    /// <summary>
    /// Probes the local Blender runtime for available and selected render backends.
    /// </summary>
    internal async Task<RenderDeviceDiagnostics> GetDeviceDiagnosticsAsync(CancellationToken cancellationToken = default)
    {
        var args = $"{BlenderRenderArgsBuilder.BuildBackgroundArgs()} --python-exit-code 1 {BlenderRenderArgsBuilder.BuildPythonExecArgument(BlenderRenderArgsBuilder.BuildDeviceConfigurationPython(RenderEngine.Cycles, forcedDevice: null))}";
        var (exitCode, stdout, stderr) = await RunProcessAsync(args, cancellationToken);
        var result = ParseInvocationResult(exitCode, stdout, stderr);

        if (result.ExitCode != 0)
        {
            m_logger.LogWarning(
                "Blender device diagnostics probe failed with exit code {ExitCode}: {Stderr}",
                result.ExitCode,
                result.Stderr);
        }

        return CreateDeviceDiagnostics(result);
    }

    /// <summary>
    /// Checks whether the Blender binary exists and is executable.
    /// </summary>
    public bool IsAvailable => File.Exists(m_blenderPath);

    internal string BlenderExecutablePath => m_blenderPath;

    internal ILogger Logger => m_logger;

    internal IWitTempStorage TempStorage => m_tempStorage;

    #endregion

    #region Tools

    internal static string BuildFrameArgs(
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
            pythonLines.Add($"scene.render.border_min_x = {task.EffectiveRenderMinX.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            pythonLines.Add($"scene.render.border_max_x = {task.EffectiveRenderMaxX.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            pythonLines.Add($"scene.render.border_min_y = {task.EffectiveRenderMinY.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            pythonLines.Add($"scene.render.border_max_y = {task.EffectiveRenderMaxY.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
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
    /// The metadata fields go off in a script of their own, before the configuration script: Blender
    /// runs each <c>--python-expr</c> on its own, so a failure in the configuration cannot skip them, and
    /// a scene whose fields cannot be switched off ends Blender before anything else is done.
    /// </summary>
    private static void AppendStampSuppression(StringBuilder args)
    {
        args.Append(' ');
        args.Append(BlenderRenderArgsBuilder.BuildPythonExecArgument(BlenderStampScript.BuildSuppressionPython()));
    }

    private static string ChunkOutputBase(string outputDir)
    {
        // One base for the whole chunk. Blender's -o appends the 4-digit frame number per rendered frame
        // ("f_0001.ext"), which is exactly what FindRenderedFile / DeleteRenderedOutputs look for. Frames
        // in a chunk are unique, so this is collision-free; the chunk also has its own outputDir.
        return Path.Combine(outputDir, "f_");
    }

    private async Task<RenderBlenderInvocationResult> RunFrameRangeAttemptAsync(
        string blendFilePath,
        int startFrame,
        int endFrame,
        string outputBase,
        RenderOptionsData options,
        RenderDevice? forcedDevice,
        CancellationToken cancellationToken)
    {
        var args = BuildFrameRangeArgs(blendFilePath, startFrame, endFrame, outputBase, options, forcedDevice);
        m_logger.LogDebug("Blender animation args: {Args}", args);

        return await RunBlenderAsync(args, cancellationToken);
    }

    internal static string BuildFrameRangeArgs(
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

    private async Task<RenderBlenderInvocationResult> RunRenderAttemptAsync(
        string blendFilePath,
        int frame,
        string outputPath,
        RenderOptionsData options,
        RenderTaskData? task,
        RenderDevice? forcedDevice,
        CancellationToken cancellationToken)
    {
        var args = BuildFrameArgs(blendFilePath, frame, outputPath, options, task, forcedDevice);
        m_logger.LogDebug("Blender args: {Args}", args);

        return await RunBlenderAsync(args, cancellationToken);
    }

    private async Task<RenderBlenderInvocationResult> RunBlenderAsync(string args, CancellationToken cancellationToken)
    {
        var (exitCode, stdout, stderr) = await RunProcessAsync(args, cancellationToken);
        var result = ParseInvocationResult(exitCode, stdout, stderr);

        LogInvocationDiagnostics(result);

        return result;
    }

    // Bounded, headless Blender probes (version, scene-resolution read, open-validate) finish in
    // seconds; a wall-clock watchdog on top of job cancellation stops a wedged one (stuck filesystem,
    // driver stall) from pinning the host activity forever when nobody cancels. Renders pass no timeout
    // (unbounded, cancellation-only). The simulation bake is legitimately long but not unbounded — it
    // carries a generous absolute ceiling as a backstop: the node keeps the job alive with progress
    // pings while it works, so a wedged bake that never returns would otherwise never be reaped.
    private static readonly TimeSpan HOST_PROBE_WALL_CLOCK_LIMIT = TimeSpan.FromMinutes(15);

    private static readonly TimeSpan BAKE_WALL_CLOCK_LIMIT = TimeSpan.FromHours(4);

    private async Task<(int ExitCode, string Stdout, string Stderr)> RunProcessAsync(
        string args, CancellationToken cancellationToken, TimeSpan? wallClockTimeout = null,
        Action<string>? onStdoutLine = null)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = m_blenderPath,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            }
        };

        process.Start();
        ProcessTreeGuard.AttachToParentLifetime(process, m_logger);

        using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (wallClockTimeout is { } timeout)
            watchdog.CancelAfter(timeout);

        // Streaming per-line reading is opt-in: a long bake prints live progress markers that must reach
        // the caller WHILE the process runs, not after ReadToEnd returns.
        var stdoutTask = onStdoutLine == null
            ? process.StandardOutput.ReadToEndAsync(watchdog.Token)
            : ReadAllLinesStreamingAsync(process.StandardOutput, onStdoutLine, watchdog.Token);
        var stderrTask = process.StandardError.ReadToEndAsync(watchdog.Token);

        try
        {
            await process.WaitForExitAsync(watchdog.Token);
        }
        catch (OperationCanceledException) when (wallClockTimeout != null && watchdog.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            try { process.Kill(entireProcessTree: true); }
            catch { /* best effort */ }
            throw new InvalidOperationException(
                $"Blender process exceeded its {wallClockTimeout.Value.TotalMinutes:0}-minute wall-clock limit and was terminated (args: {args}).");
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); }
            catch { /* best effort */ }
            throw;
        }

        return (process.ExitCode, await stdoutTask, await stderrTask);
    }

    /// <summary>
    /// Finds the bake script's fail-fast "RigidBodyDiskCache: ..." error in raw stdout — used when the
    /// early exit surfaces as a non-zero process exit, where the manifest may not be parsed at all.
    /// </summary>
    private static string? ExtractRigidBodyDiskCacheError(string stdout)
    {
        const string marker = "RigidBodyDiskCache:";
        var index = stdout.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
            return null;

        var start = index + marker.Length;
        var end = stdout.IndexOfAny(['\r', '\n', '"'], start);
        var message = (end < 0 ? stdout[start..] : stdout[start..end]).Trim();
        return message.Length > 0 ? message : null;
    }

    /// <summary>
    /// Reads stdout line-by-line, invoking <paramref name="onLine"/> per line AS IT ARRIVES (live
    /// progress), while still accumulating the full text for the caller's post-run parsing. A throwing
    /// callback never fails the run — progress is informational.
    /// </summary>
    private static async Task<string> ReadAllLinesStreamingAsync(
        StreamReader reader, Action<string> onLine, CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            builder.AppendLine(line);
            try { onLine(line); }
            catch { /* progress is informational */ }
        }

        return builder.ToString();
    }

    private RenderBlenderInvocationResult ParseInvocationResult(int exitCode, string stdout, string stderr)
    {
        return new RenderBlenderInvocationResult
        {
            ExitCode = exitCode,
            Stdout = stdout,
            Stderr = stderr,
            SelectedRenderBackend = ParseSelectedRenderDevice(stdout),
            AvailableGpuBackends = ParseAvailableGpuBackends(stdout),
            SelectionMessage = ParseMarker(stdout, SELECTION_MESSAGE_PREFIX),
            StampsRefused = ParseMarker(stdout, BlenderStampScript.REFUSED_MARKER)
        };
    }

    private RenderDeviceDiagnostics CreateDeviceDiagnostics(RenderBlenderInvocationResult result)
    {
        return new RenderDeviceDiagnostics
        {
            AvailableRenderBackends = ParseAvailableRenderBackends(result.Stdout),
            SelectedRenderBackend = result.SelectedRenderBackend,
            SelectionMessage = result.SelectionMessage,
            UsesGpuForRendering = IsGpuBackend(result.SelectedRenderBackend)
        };
    }

    private void LogInvocationDiagnostics(RenderBlenderInvocationResult result)
    {
        if (result.SelectedRenderBackend.HasValue)
            m_logger.LogDebug("Blender selected render backend: {RenderDevice}", result.SelectedRenderBackend.Value);

        if (!string.IsNullOrWhiteSpace(result.SelectionMessage))
            m_logger.LogDebug("Blender render backend selection: {Message}", result.SelectionMessage);

        if (!string.IsNullOrWhiteSpace(result.Stdout))
            m_logger.LogDebug("Blender stdout: {Stdout}", result.Stdout.Trim());
    }

    private void EnsureSuccessfulRender(RenderBlenderInvocationResult result)
    {
        if (result.ExitCode == 0)
            return;

        m_logger.LogError("Blender failed (exit code {ExitCode}):\nstdout: {Stdout}\nstderr: {Stderr}",
            result.ExitCode, result.Stdout, result.Stderr);

        var failureMessage = BuildFailureMessage(result);
        throw new InvalidOperationException(
            $"Blender render failed with exit code {result.ExitCode}: {failureMessage}");
    }

    private static string BuildFailureMessage(RenderBlenderInvocationResult result)
    {
        if (result.StampsRefused != null)
            return BlenderStampScript.BuildRefusedMessage(result.StampsRefused);

        var stdoutSummary = ExtractFailureSummary(result.Stdout);
        var stderrSummary = ExtractFailureSummary(result.Stderr);

        if (!string.IsNullOrWhiteSpace(stdoutSummary))
        {
            if (string.IsNullOrWhiteSpace(stderrSummary)
                || stderrSummary.Contains("Unable to find the Python binary", StringComparison.OrdinalIgnoreCase))
            {
                return stdoutSummary;
            }

            if (string.Equals(stdoutSummary, stderrSummary, StringComparison.OrdinalIgnoreCase))
                return stdoutSummary;

            return $"{stdoutSummary} | stderr: {stderrSummary}";
        }

        return string.IsNullOrWhiteSpace(stderrSummary)
            ? "Blender reported a non-zero exit code without diagnostics."
            : stderrSummary;
    }

    private static string? ExtractFailureSummary(string output)
    {
        if (string.IsNullOrWhiteSpace(output))
            return null;

        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(me => me.Trim())
            .Where(me => !string.IsNullOrWhiteSpace(me))
            .ToArray();

        if (lines.Length == 0)
            return null;

        foreach (var line in lines)
        {
            var reportsIndex = line.IndexOf("| ERROR ", StringComparison.OrdinalIgnoreCase);
            if (reportsIndex >= 0)
                return line[(reportsIndex + "| ERROR ".Length)..].Trim();
        }

        var blenderErrorLine = lines.FirstOrDefault(me => me.Contains("error", StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(blenderErrorLine))
            return NormalizeFailureLine(blenderErrorLine);

        return NormalizeFailureLine(lines[^1]);
    }

    private static string NormalizeFailureLine(string line)
    {
        var normalized = line.Trim();
        var blenderPrefixIndex = normalized.IndexOf(" : ", StringComparison.Ordinal);
        if (blenderPrefixIndex > 0 && normalized[..blenderPrefixIndex].EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            normalized = normalized[(blenderPrefixIndex + 3)..].Trim();

        return normalized;
    }

    private static bool IsGpuBackend(RenderDevice? device)
    {
        return device is RenderDevice.CUDA or RenderDevice.OPTIX or RenderDevice.HIP or RenderDevice.METAL;
    }

    // Per-node (per-process) memo of GPU-backend health, shared across every frame/chunk this node
    // renders: once a backend renders successfully we prefer it; once one crashes (non-OOM) we skip it.
    // The node's GPU + driver are process-stable, so learning this once avoids re-crashing every frame.
    private static readonly object s_deviceMemoLock = new();
    private static RenderDevice? s_knownGoodGpuBackend;
    private static readonly HashSet<RenderDevice> s_knownBadGpuBackends = [];

    /// <summary>
    /// Runs one render with the smart device ladder: prefer the node's known-good GPU backend (else
    /// auto-probe); on a GPU failure try the next available GPU backend, or drop straight to CPU on an
    /// out-of-memory failure; CPU last. <paramref name="runAttempt"/> forces the given device
    /// (null = auto-probe); <paramref name="onBeforeRetry"/> clears partial outputs between attempts.
    /// </summary>
    private async Task<RenderBlenderInvocationResult> RenderWithDeviceFallbackAsync(
        RenderEngine engine,
        Func<RenderDevice?, Task<RenderBlenderInvocationResult>> runAttempt,
        Action onBeforeRetry,
        string renderDescription)
    {
        // The GPU device ladder is a Cycles-only concept. Eevee / Grease Pencil have no CPU/CUDA/OPTIX
        // device to fall back to (they render through OpenGL), and their device-config emits an
        // unparseable backend marker with an empty availability list — running them through the ladder
        // would (a) retry a hard failure with byte-identical arguments and (b) let a failure blacklist
        // (or a success re-key) the Cycles GPU memo across engines. Run them exactly once.
        if (engine != RenderEngine.Cycles)
            return await runAttempt(null);

        // Track the device we REQUESTED, not just the one Blender reported: a hard crash (SIGABRT /
        // exit 134, e.g. a Metal "Copying Attributes to device" abort) can abort the process before its
        // stdout buffer — which carries the OUTWIT_RENDER_BACKEND marker — is flushed, leaving us unable
        // to parse the selected backend. We must still fall back in that case, so the decision keys on
        // "did we run on something other than CPU?", which we always know from the request.
        var requested = SnapshotPreferredFirstAttempt();
        var result = await runAttempt(requested);

        while (true)
        {
            if (result.ExitCode == 0)
            {
                RememberBackendSuccess(result.SelectedRenderBackend);
                return result;
            }

            // The scene refused to switch its metadata fields off: no device renders it, and the
            // device that was asked for did not fail, so it is neither retried nor remembered as bad.
            if (result.StampsRefused != null)
                return result;

            var outOfMemory = IndicatesOutOfMemory(result.Stderr);
            var outcome = RenderDeviceFallbackPlanner.ResolveAfterFailure(
                requested, result.SelectedRenderBackend, result.AvailableGpuBackends,
                outOfMemory, SnapshotFailedGpuBackends());

            if (outcome.Done || outcome.NextDevice is not { } next)
                return result;

            if (outcome.BackendToBlacklist is { } bad)
                RememberBackendFailure(bad);

            m_logger.LogWarning(
                "Blender {Description} failed on {Failed} (exit {ExitCode}{Oom}); retrying on {Next}. {Message}",
                renderDescription, result.SelectedRenderBackend?.ToString() ?? requested?.ToString() ?? "GPU",
                result.ExitCode, outOfMemory ? ", out of memory" : string.Empty, next,
                result.SelectionMessage ?? string.Empty);

            onBeforeRetry();
            requested = next;
            result = await runAttempt(next);
        }
    }

    private static RenderDevice? SnapshotPreferredFirstAttempt()
    {
        lock (s_deviceMemoLock)
            return RenderDeviceFallbackPlanner.PreferredFirstAttempt(s_knownGoodGpuBackend, s_knownBadGpuBackends);
    }

    private static IReadOnlyCollection<RenderDevice> SnapshotFailedGpuBackends()
    {
        lock (s_deviceMemoLock)
            return s_knownBadGpuBackends.ToArray();
    }

    private static void RememberBackendSuccess(RenderDevice? backend)
    {
        if (backend is not { } device || !IsGpuBackend(device))
            return;

        lock (s_deviceMemoLock)
        {
            s_knownGoodGpuBackend = device;
            s_knownBadGpuBackends.Remove(device);
        }
    }

    private static void RememberBackendFailure(RenderDevice backend)
    {
        lock (s_deviceMemoLock)
        {
            s_knownBadGpuBackends.Add(backend);
            if (s_knownGoodGpuBackend == backend)
                s_knownGoodGpuBackend = null;
        }
    }

    private static bool IndicatesOutOfMemory(string stderr)
    {
        if (string.IsNullOrEmpty(stderr))
            return false;

        // Covers "CUDA error: Out of memory", "OptiX ... out of memory", HIP/Metal allocation failures.
        return stderr.Contains("out of memory", StringComparison.OrdinalIgnoreCase)
            || stderr.Contains("failed to allocate", StringComparison.OrdinalIgnoreCase);
    }

    private static void DeleteRenderedOutputs(string outputBasePath, int frame, RenderFormat format)
    {
        var renderedPath = FindRenderedFile(outputBasePath, frame, format);
        if (renderedPath != null && File.Exists(renderedPath))
        {
            try
            {
                File.Delete(renderedPath);
            }
            catch
            {
            }
        }
    }

    private static string[] ParseAvailableRenderBackends(string stdout)
    {
        var value = ParseMarker(stdout, AVAILABLE_BACKENDS_PREFIX);
        if (string.IsNullOrWhiteSpace(value))
            return [];

        return value
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static RenderDevice[] ParseAvailableGpuBackends(string stdout)
    {
        return ParseAvailableRenderBackends(stdout)
            .Select(name => Enum.TryParse<RenderDevice>(name, ignoreCase: true, out var device) ? device : (RenderDevice?)null)
            .Where(device => device is { } d && IsGpuBackend(d))
            .Select(device => device!.Value)
            .Distinct()
            .ToArray();
    }

    private static RenderDevice? ParseSelectedRenderDevice(string stdout)
    {
        var value = ParseMarker(stdout, SELECTED_BACKEND_PREFIX);
        if (Enum.TryParse<RenderDevice>(value, ignoreCase: true, out var device))
            return device;

        return null;
    }

    private static string? ParseMarker(string stdout, string prefix)
    {
        foreach (var line in stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith(prefix, StringComparison.Ordinal))
                return line[prefix.Length..].Trim();
        }

        return null;
    }

    private static string Tail(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            return value ?? string.Empty;

        return value[^maxLength..];
    }

    private static string? FindRenderedFile(string outputBasePath, int frame, RenderFormat format)
    {
        var ext = BlenderRenderArgsBuilder.FormatToExtension(format);
        var dir = Path.GetDirectoryName(outputBasePath) ?? ".";
        var baseName = Path.GetFileName(outputBasePath);

        // Blender appends frame number as 4-digit suffix: output0001.png
        var candidates = new[]
        {
            $"{outputBasePath}{frame:D4}{ext}",
            Path.Combine(dir, $"{baseName}{frame:D4}{ext}"),
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    #endregion
}
