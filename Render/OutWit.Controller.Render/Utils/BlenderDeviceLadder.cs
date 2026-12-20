using Microsoft.Extensions.Logging;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// The smart device ladder of a Cycles render: prefer the node's known-good GPU backend (else
/// auto-probe); on a GPU failure try the next available GPU backend, or drop straight to CPU on an
/// out-of-memory failure; CPU last. The node's memo of good and bad backends lives here, shared by every
/// render of the process. Extracted from <see cref="BlenderRunner"/>; the decisions themselves are
/// <see cref="RenderDeviceFallbackPlanner"/>'s.
/// <para>
/// A GPU that fails render after render is left alone for a while (<see cref="RenderGpuRest"/>), so that a node does not
/// pay for a failed attempt with every chunk, and is then tried again, so that one bad hour of a driver does not keep
/// a fast node on its CPU until it restarts.
/// </para>
/// </summary>
internal static class BlenderDeviceLadder
{
    #region Constants

    // Per-node (per-process) memo of GPU-backend health, shared across every frame/chunk this node
    // renders: once a backend renders successfully we prefer it; once one crashes (non-OOM) we skip it.
    // The node's GPU + driver are process-stable, so learning this once avoids re-crashing every frame.
    private static readonly object DEVICE_MEMO_LOCK = new();

    private static readonly HashSet<RenderDevice> KNOWN_BAD_GPU_BACKENDS = [];

    /// <summary>
    /// The exit code an attempt is given when Blender exited with 0 and Cycles had said that the GPU failed.
    /// </summary>
    public const int DEVICE_FAILED_EXIT_CODE = -3;

    private static readonly RenderGpuRest GPU_REST = new();

    #endregion

    #region Fields

    private static RenderDevice? m_knownGoodGpuBackend;

    #endregion

    #region Functions

    /// <summary>
    /// Runs one render with the smart device ladder. <paramref name="runAttempt"/> forces the given device
    /// (null = auto-probe); <paramref name="onBeforeRetry"/> clears partial outputs between attempts.
    /// </summary>
    /// <param name="engine">The render engine; only Cycles has a device ladder.</param>
    /// <param name="runAttempt">Runs one attempt on a device.</param>
    /// <param name="onBeforeRetry">Clears what a failed attempt left.</param>
    /// <param name="renderDescription">What is rendered, for the log.</param>
    /// <param name="logger">The logger a retry is reported to.</param>
    /// <returns>The last attempt's result.</returns>
    public static async Task<RenderBlenderInvocationResult> RenderAsync(
        RenderEngine engine,
        Func<RenderDevice?, Task<RenderBlenderInvocationResult>> runAttempt,
        Action onBeforeRetry,
        string renderDescription,
        ILogger logger)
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
        var result = Held(await runAttempt(requested));
        var gpuFailed = false;

        while (true)
        {
            if (result.ExitCode == 0)
            {
                RememberBackendSuccess(result.SelectedRenderBackend);
                if (gpuFailed && !BlenderInvocationParser.IsGpuBackend(result.SelectedRenderBackend))
                    RememberGpuFailure(logger);
                return result;
            }

            // The scene refused to switch its metadata fields off, or does not hold what the render needs
            // of it: no device renders it, and the device that was asked for did not fail, so it is
            // neither retried nor remembered as bad.
            if (result.StampsRefused != null || result.ConfigurationRefused != null)
                return result;

            // A GPU that stopped working is not asked again through another backend: each would take as long to give up.
            var stalled = result.ExitCode == BlenderProcess.STALLED_EXIT_CODE;
            var outOfMemory = IndicatesOutOfMemory(result.Stderr) || IndicatesOutOfMemory(result.Stdout);
            var outcome = RenderDeviceFallbackPlanner.ResolveAfterFailure(
                requested, result.SelectedRenderBackend, result.AvailableGpuBackends,
                outOfMemory || stalled, SnapshotFailedGpuBackends());

            if (outcome.Done || outcome.NextDevice is not { } next)
                return result;

            if (outcome.BackendToBlacklist is { } bad)
                RememberBackendFailure(bad);

            // Memory is the scene's need, not the GPU's failure: the next scene may fit. A crash that took the backend's
            // marker with it counts: whatever was tried, it was not asked to be the CPU.
            gpuFailed |= requested != RenderDevice.CPU && !outOfMemory && (result.SelectedRenderBackend ?? requested) != RenderDevice.CPU;
            if (gpuFailed && stalled)
                GpuStalled(logger);

            logger.LogWarning(
                "Blender {Description} failed on {Failed} (exit {ExitCode}{Oom}); retrying on {Next}. {Message}",
                renderDescription, result.SelectedRenderBackend?.ToString() ?? requested?.ToString() ?? "GPU",
                result.ExitCode, outOfMemory ? ", out of memory" : string.Empty, next,
                result.SelectionMessage ?? string.Empty);

            onBeforeRetry();
            requested = next;
            result = Held(await runAttempt(next));
        }
    }

    /// <summary>
    /// Forgets the backends this process learned to be good or bad, as a node that has just started.
    /// </summary>
    internal static void ForgetBackends()
    {
        lock (DEVICE_MEMO_LOCK)
        {
            KNOWN_BAD_GPU_BACKENDS.Clear();
            m_knownGoodGpuBackend = null;
            GPU_REST.End();
        }
    }

    /// <summary>
    /// Ends the rest of a GPU that had failed, so that the next render tries it: what a benchmark asks for, whose
    /// rate stands for the node long after the rest.
    /// </summary>
    internal static void EndGpuRest()
    {
        lock (DEVICE_MEMO_LOCK)
            GPU_REST.End();
    }

    #endregion

    #region Tools

    /// <summary>
    /// An attempt on a GPU that Blender ended with 0 although Cycles had said that the device failed is a failed one:
    /// its frames may be black, or hold no object where there are some.
    /// </summary>
    private static RenderBlenderInvocationResult Held(RenderBlenderInvocationResult result)
    {
        if (result.ExitCode == 0 && result.DeviceFailed && BlenderInvocationParser.IsGpuBackend(result.SelectedRenderBackend))
            result.ExitCode = DEVICE_FAILED_EXIT_CODE;

        return result;
    }

    private static void RememberGpuFailure(ILogger logger)
    {
        lock (DEVICE_MEMO_LOCK)
        {
            if (!GPU_REST.Fail())
                return;
        }

        logger.LogWarning("The GPU failed {Failures} renders in a row: the next {Minutes} minutes render on the CPU", RenderGpuRest.FAILURES, RenderGpuRest.REST.TotalMinutes);
    }

    private static void GpuStalled(ILogger logger)
    {
        lock (DEVICE_MEMO_LOCK)
            GPU_REST.Begin();

        logger.LogWarning("A render on the GPU had stopped working: the next {Minutes} minutes render on the CPU", RenderGpuRest.REST.TotalMinutes);
    }

    private static RenderDevice? SnapshotPreferredFirstAttempt()
    {
        lock (DEVICE_MEMO_LOCK)
            return GPU_REST.IsResting ? RenderDevice.CPU : RenderDeviceFallbackPlanner.PreferredFirstAttempt(m_knownGoodGpuBackend, KNOWN_BAD_GPU_BACKENDS);
    }

    private static IReadOnlyCollection<RenderDevice> SnapshotFailedGpuBackends()
    {
        lock (DEVICE_MEMO_LOCK)
            return KNOWN_BAD_GPU_BACKENDS.ToArray();
    }

    private static void RememberBackendSuccess(RenderDevice? backend)
    {
        if (backend is not { } device || !BlenderInvocationParser.IsGpuBackend(device))
            return;

        lock (DEVICE_MEMO_LOCK)
        {
            m_knownGoodGpuBackend = device;
            KNOWN_BAD_GPU_BACKENDS.Remove(device);
            GPU_REST.End();
        }
    }

    private static void RememberBackendFailure(RenderDevice backend)
    {
        lock (DEVICE_MEMO_LOCK)
        {
            KNOWN_BAD_GPU_BACKENDS.Add(backend);
            if (m_knownGoodGpuBackend == backend)
                m_knownGoodGpuBackend = null;
        }
    }

    private static bool IndicatesOutOfMemory(string output)
    {
        if (string.IsNullOrEmpty(output))
            return false;

        // Covers "CUDA error: Out of memory", "OptiX ... out of memory", "System is out of GPU memory" and "System is
        // out of GPU and shared host memory" (Cycles' own words), HIP/Metal allocation failures. Blender writes its
        // messages to either stream.
        return output.Contains("out of memory", StringComparison.OrdinalIgnoreCase)
            || output.Contains("System is out of GPU", StringComparison.OrdinalIgnoreCase)
            || output.Contains("failed to allocate", StringComparison.OrdinalIgnoreCase);
    }

    #endregion
}
