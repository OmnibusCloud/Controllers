using Microsoft.Extensions.Logging;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// The smart device ladder of a Cycles render: prefer the node's known-good GPU backend (else
/// auto-probe); on a GPU failure try the next available GPU backend, or drop straight to CPU on an
/// out-of-memory failure; CPU last. The node's memo of good and bad backends lives here, shared by every
/// render of the process. Extracted from <see cref="BlenderRunner"/>; the decisions themselves are
/// <see cref="RenderDeviceFallbackPlanner"/>'s.
/// </summary>
internal static class BlenderDeviceLadder
{
    #region Constants

    // Per-node (per-process) memo of GPU-backend health, shared across every frame/chunk this node
    // renders: once a backend renders successfully we prefer it; once one crashes (non-OOM) we skip it.
    // The node's GPU + driver are process-stable, so learning this once avoids re-crashing every frame.
    private static readonly object DEVICE_MEMO_LOCK = new();

    private static readonly HashSet<RenderDevice> KNOWN_BAD_GPU_BACKENDS = [];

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
        var result = await runAttempt(requested);

        while (true)
        {
            if (result.ExitCode == 0)
            {
                RememberBackendSuccess(result.SelectedRenderBackend);
                return result;
            }

            // The scene refused to switch its metadata fields off, or does not hold what the render needs
            // of it: no device renders it, and the device that was asked for did not fail, so it is
            // neither retried nor remembered as bad.
            if (result.StampsRefused != null || result.ConfigurationRefused != null)
                return result;

            var outOfMemory = IndicatesOutOfMemory(result.Stderr);
            var outcome = RenderDeviceFallbackPlanner.ResolveAfterFailure(
                requested, result.SelectedRenderBackend, result.AvailableGpuBackends,
                outOfMemory, SnapshotFailedGpuBackends());

            if (outcome.Done || outcome.NextDevice is not { } next)
                return result;

            if (outcome.BackendToBlacklist is { } bad)
                RememberBackendFailure(bad);

            logger.LogWarning(
                "Blender {Description} failed on {Failed} (exit {ExitCode}{Oom}); retrying on {Next}. {Message}",
                renderDescription, result.SelectedRenderBackend?.ToString() ?? requested?.ToString() ?? "GPU",
                result.ExitCode, outOfMemory ? ", out of memory" : string.Empty, next,
                result.SelectionMessage ?? string.Empty);

            onBeforeRetry();
            requested = next;
            result = await runAttempt(next);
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
        }
    }

    #endregion

    #region Tools

    private static RenderDevice? SnapshotPreferredFirstAttempt()
    {
        lock (DEVICE_MEMO_LOCK)
            return RenderDeviceFallbackPlanner.PreferredFirstAttempt(m_knownGoodGpuBackend, KNOWN_BAD_GPU_BACKENDS);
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

    private static bool IndicatesOutOfMemory(string stderr)
    {
        if (string.IsNullOrEmpty(stderr))
            return false;

        // Covers "CUDA error: Out of memory", "OptiX ... out of memory", HIP/Metal allocation failures.
        return stderr.Contains("out of memory", StringComparison.OrdinalIgnoreCase)
            || stderr.Contains("failed to allocate", StringComparison.OrdinalIgnoreCase);
    }

    #endregion
}
