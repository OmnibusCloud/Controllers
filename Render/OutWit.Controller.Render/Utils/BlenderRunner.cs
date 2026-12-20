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
    #region Constants

    // Bounded, headless Blender probes (version, scene-resolution read, open-validate) finish in
    // seconds; a wall-clock watchdog on top of job cancellation stops a wedged one (stuck filesystem,
    // driver stall) from pinning the host activity forever when nobody cancels. Renders pass no timeout:
    // a render takes what it takes, and is ended only when it has stopped working (BlenderStallWatch: it
    // prints nothing and uses no processor time). The simulation bake is legitimately long but not unbounded — it
    // carries a generous absolute ceiling as a backstop: the node keeps the job alive with progress
    // pings while it works, so a wedged bake that never returns would otherwise never be reaped.
    private static readonly TimeSpan HOST_PROBE_WALL_CLOCK_LIMIT = TimeSpan.FromMinutes(15);

    private static readonly TimeSpan BAKE_WALL_CLOCK_LIMIT = TimeSpan.FromHours(4);

    #endregion

    #region Fields

    private readonly string m_blenderPath;
    private readonly ILogger m_logger;
    private readonly IWitTempStorage m_tempStorage;
    private readonly BlenderProcess m_process;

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
        m_process = new BlenderProcess(m_blenderPath, logger);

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

        var result = await BlenderDeviceLadder.RenderAsync(
            options.Engine,
            device => RunRenderAttemptAsync(blendFilePath, frame, outputPath, options, task, device, cancellationToken),
            () => BlenderRenderedFiles.Delete(outputPath, frame, options.Format),
            $"render frame {frame}",
            m_logger);

        EnsureSuccessfulRender(result);

        var renderedPath = BlenderRenderedFiles.Find(outputPath, frame, options.Format);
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
        var outputBase = BlenderFrameCommandLine.ChunkOutputBase(outputDir);

        m_logger.LogInformation("Blender animation render: {Count} frames ({First}..{Last}) in one process from {BlendFile}",
            tasks.Count, startFrame, endFrame, blendFilePath);

        var result = await BlenderDeviceLadder.RenderAsync(
            options.Engine,
            device => RunFrameRangeAttemptAsync(blendFilePath, startFrame, endFrame, outputBase, options, device, cancellationToken),
            () =>
            {
                foreach (var task in tasks)
                    BlenderRenderedFiles.Delete(outputBase, task.Frame, options.Format);
            },
            $"animation render {startFrame}..{endFrame}",
            m_logger);

        EnsureSuccessfulRender(result);

        var outputs = new List<RenderBatchFrameResult>(tasks.Count);
        foreach (var task in tasks)
        {
            var renderedPath = BlenderRenderedFiles.Find(outputBase, task.Frame, options.Format);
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
        var (exitCode, stdout, _) = await m_process.RunAsync($"{BlenderRenderArgsBuilder.BuildBackgroundArgs()} --version", cancellationToken, HOST_PROBE_WALL_CLOCK_LIMIT);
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
        var (exitCode, stdout, stderr) = await m_process.RunAsync(args, cancellationToken, HOST_PROBE_WALL_CLOCK_LIMIT);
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
            validationProcessResult = await m_process.RunAsync(args, cancellationToken, HOST_PROBE_WALL_CLOCK_LIMIT);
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
            var (exitCode, stdout, stderr) = await m_process.RunAsync(args, cancellationToken, BAKE_WALL_CLOCK_LIMIT, onLine);

            if (exitCode != 0)
            {
                // The fail-fast guards (e.g. a disk-cached rigid body world) print their manifest and
                // exit early — depending on the Blender build that exit can surface as non-zero under
                // --python-exit-code. Prefer their SPECIFIC actionable error over the generic failure.
                var earlyDiskError = BlenderInvocationParser.ExtractRigidBodyDiskCacheError(stdout);
                if (earlyDiskError != null)
                    throw new InvalidOperationException(earlyDiskError);

                throw new InvalidOperationException(
                    $"Blender bake process failed (exit {exitCode}). stderr tail: {BlenderInvocationParser.Tail(stderr, 800)}");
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
            var (exitCode, stdout, stderr) = await m_process.RunAsync(args, cancellationToken, stallWatch: BlenderStallWatch.For(engine));
            var invocation = BlenderInvocationParser.Parse(exitCode, stdout, stderr);
            LogInvocationDiagnostics(invocation);

            EnsureSuccessfulRender(invocation);

            var timing = BlenderBenchmarkScript.ParseResult(stdout);
            if (timing == null)
                throw new InvalidOperationException(
                    "Benchmark render completed but produced no timing markers. " +
                    $"stdout tail: {BlenderInvocationParser.Tail(stdout, 500)}");

            return new RenderBenchmarkRunData
            {
                Engine = engine,
                Samples = samples,
                ResolutionX = resolution,
                ResolutionY = resolution,
                FramesRendered = timing.Value.Frames,
                RenderSeconds = timing.Value.RenderSeconds,
                SelectedRenderBackend = invocation.SelectedRenderBackend,
                RawBackend = BlenderInvocationParser.ParseMarker(stdout, BlenderInvocationParser.SELECTED_BACKEND_PREFIX),
                AvailableRenderBackends = BlenderInvocationParser.ParseAvailableRenderBackends(stdout),
                SelectionMessage = invocation.SelectionMessage,
                UsesGpu = BlenderInvocationParser.IsGpuBackend(invocation.SelectedRenderBackend)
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
        var result = await RunDeviceProbeAsync(cancellationToken);
        return BlenderInvocationParser.CreateDeviceDiagnostics(result);
    }

    /// <summary>
    /// Runs the device probe (<see cref="BuildDeviceProbeArgs"/>) and reads its backend markers. A probe that
    /// exits with a code other than zero is logged as a warning.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The probe's exit code, output and markers.</returns>
    internal async Task<RenderBlenderInvocationResult> RunDeviceProbeAsync(CancellationToken cancellationToken = default)
    {
        var (exitCode, stdout, stderr) = await m_process.RunAsync(BuildDeviceProbeArgs(), cancellationToken);
        var result = BlenderInvocationParser.Parse(exitCode, stdout, stderr);

        if (result.ExitCode != 0)
        {
            m_logger.LogWarning(
                "Blender device diagnostics probe failed with exit code {ExitCode}: {Stderr}",
                result.ExitCode,
                result.Stderr);
        }

        return result;
    }

    /// <summary>
    /// Checks whether the Blender binary exists and is executable.
    /// </summary>
    public bool IsAvailable => File.Exists(m_blenderPath);

    internal string BlenderExecutablePath => m_blenderPath;

    internal ILogger Logger => m_logger;

    internal IWitTempStorage TempStorage => m_tempStorage;

    internal BlenderProcess Process => m_process;

    #endregion

    #region Tools

    /// <summary>
    /// The command line of the device probe: Blender with no scene, and the Cycles device configuration
    /// (<see cref="BlenderRenderArgsBuilder.BuildDeviceConfigurationPython"/>, auto-probe) as its only script,
    /// which prints the backend markers. A failure of the script ends Blender with exit code 1.
    /// </summary>
    /// <returns>The command line.</returns>
    internal static string BuildDeviceProbeArgs()
    {
        var python = BlenderRenderArgsBuilder.BuildDeviceConfigurationPython(RenderEngine.Cycles, forcedDevice: null);
        return $"{BlenderRenderArgsBuilder.BuildBackgroundArgs()} --python-exit-code 1 {BlenderRenderArgsBuilder.BuildPythonExecArgument(python)}";
    }

    internal static string BuildFrameArgs(
        string blendFilePath,
        int frame,
        string outputPath,
        RenderOptionsData options,
        RenderTaskData? task,
        RenderDevice? forcedDevice)
    {
        return BlenderFrameCommandLine.BuildFrameArgs(blendFilePath, frame, outputPath, options, task, forcedDevice);
    }

    internal static string BuildFrameRangeArgs(
        string blendFilePath,
        int startFrame,
        int endFrame,
        string outputBase,
        RenderOptionsData options,
        RenderDevice? forcedDevice)
    {
        return BlenderFrameCommandLine.BuildFrameRangeArgs(blendFilePath, startFrame, endFrame, outputBase, options, forcedDevice);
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

        return await RunBlenderAsync(args, options.Engine, cancellationToken);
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

        return await RunBlenderAsync(args, options.Engine, cancellationToken);
    }

    private async Task<RenderBlenderInvocationResult> RunBlenderAsync(string args, RenderEngine engine, CancellationToken cancellationToken)
    {
        var (exitCode, stdout, stderr) = await m_process.RunAsync(args, cancellationToken, stallWatch: BlenderStallWatch.For(engine));
        var result = BlenderInvocationParser.Parse(exitCode, stdout, stderr);

        LogInvocationDiagnostics(result);

        return result;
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

        var failureMessage = BlenderInvocationParser.BuildFailureMessage(result);
        throw new InvalidOperationException(
            $"Blender render failed with exit code {result.ExitCode}: {failureMessage}");
    }

    #endregion
}
