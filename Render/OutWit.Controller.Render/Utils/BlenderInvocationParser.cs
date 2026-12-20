namespace OutWit.Controller.Render.Utils;

/// <summary>
/// Reads what one Blender process printed: the render backend markers the controller's device Python
/// prints (<c>OUTWIT_RENDER_AVAILABLE</c>, <c>OUTWIT_RENDER_BACKEND</c>, <c>OUTWIT_RENDER_MESSAGE</c>),
/// the stamp script's refusal, and a short failure summary for an exit that is not zero. Stateless;
/// extracted from <see cref="BlenderRunner"/>.
/// </summary>
internal static class BlenderInvocationParser
{
    #region Constants

    public const string AVAILABLE_BACKENDS_PREFIX = "OUTWIT_RENDER_AVAILABLE=";

    public const string SELECTED_BACKEND_PREFIX = "OUTWIT_RENDER_BACKEND=";

    public const string SELECTION_MESSAGE_PREFIX = "OUTWIT_RENDER_MESSAGE=";

    /// <summary>
    /// What Cycles prints once, after the message of the first error of a compute device (CUDA, OptiX, HIP, Metal),
    /// and at no other time.
    /// </summary>
    public const string DEVICE_ERROR_MARKER = "Refer to the Cycles GPU rendering documentation for possible solutions";

    private const string RIGID_BODY_DISK_CACHE_MARKER = "RigidBodyDiskCache:";

    #endregion

    #region Functions

    /// <summary>
    /// The invocation result of one process: its exit code and output, and the markers read from it.
    /// </summary>
    /// <param name="exitCode">The process's exit code.</param>
    /// <param name="stdout">Its standard output.</param>
    /// <param name="stderr">Its standard error.</param>
    /// <returns>The result.</returns>
    public static RenderBlenderInvocationResult Parse(int exitCode, string stdout, string stderr)
    {
        return new RenderBlenderInvocationResult
        {
            ExitCode = exitCode,
            Stdout = stdout,
            Stderr = stderr,
            SelectedRenderBackend = ParseSelectedRenderDevice(stdout),
            AvailableGpuBackends = ParseAvailableGpuBackends(stdout),
            SelectionMessage = ParseMarker(stdout, SELECTION_MESSAGE_PREFIX),
            StampsRefused = ParseMarker(stdout, BlenderStampScript.REFUSED_MARKER),
            DeviceFailed = stdout.Contains(DEVICE_ERROR_MARKER, StringComparison.Ordinal) || stderr.Contains(DEVICE_ERROR_MARKER, StringComparison.Ordinal)
        };
    }

    /// <summary>
    /// The device diagnostics a probe run reports.
    /// </summary>
    /// <param name="result">The probe's invocation result.</param>
    /// <returns>The diagnostics.</returns>
    public static RenderDeviceDiagnostics CreateDeviceDiagnostics(RenderBlenderInvocationResult result)
    {
        return new RenderDeviceDiagnostics
        {
            AvailableRenderBackends = ParseAvailableRenderBackends(result.Stdout),
            SelectedRenderBackend = result.SelectedRenderBackend,
            SelectionMessage = result.SelectionMessage,
            UsesGpuForRendering = IsGpuBackend(result.SelectedRenderBackend)
        };
    }

    /// <summary>
    /// A short message for a failed render: the stamp refusal when there was one, else the first error
    /// line Blender printed.
    /// </summary>
    /// <param name="result">The failed invocation.</param>
    /// <returns>The message.</returns>
    public static string BuildFailureMessage(RenderBlenderInvocationResult result)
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

    /// <summary>
    /// Whether a backend renders on a GPU.
    /// </summary>
    /// <param name="device">The backend; null for none.</param>
    /// <returns>True for CUDA, OptiX, HIP and Metal.</returns>
    public static bool IsGpuBackend(RenderDevice? device)
    {
        return device is RenderDevice.CUDA or RenderDevice.OPTIX or RenderDevice.HIP or RenderDevice.METAL;
    }

    /// <summary>
    /// The backends the device Python found devices for, as it printed them.
    /// </summary>
    /// <param name="stdout">Blender's standard output.</param>
    /// <returns>The backend names, each once; empty when none was printed.</returns>
    public static string[] ParseAvailableRenderBackends(string stdout)
    {
        var value = ParseMarker(stdout, AVAILABLE_BACKENDS_PREFIX);
        if (string.IsNullOrWhiteSpace(value))
            return [];

        return value
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// The value of the first line that starts with a marker.
    /// </summary>
    /// <param name="stdout">Blender's standard output.</param>
    /// <param name="prefix">The marker, with its equals sign.</param>
    /// <returns>The trimmed rest of the line; null when no line carries the marker.</returns>
    public static string? ParseMarker(string stdout, string prefix)
    {
        foreach (var line in stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith(prefix, StringComparison.Ordinal))
                return line[prefix.Length..].Trim();
        }

        return null;
    }

    /// <summary>
    /// The last characters of a text.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="maxLength">How many characters to keep.</param>
    /// <returns>The text, or its last <paramref name="maxLength"/> characters.</returns>
    public static string Tail(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            return value ?? string.Empty;

        return value[^maxLength..];
    }

    /// <summary>
    /// Finds the bake script's fail-fast "RigidBodyDiskCache: ..." error in raw stdout — used when the
    /// early exit surfaces as a non-zero process exit, where the manifest may not be parsed at all.
    /// </summary>
    /// <param name="stdout">Blender's standard output.</param>
    /// <returns>The error's message; null when there is none.</returns>
    public static string? ExtractRigidBodyDiskCacheError(string stdout)
    {
        var index = stdout.IndexOf(RIGID_BODY_DISK_CACHE_MARKER, StringComparison.Ordinal);
        if (index < 0)
            return null;

        var start = index + RIGID_BODY_DISK_CACHE_MARKER.Length;
        var end = stdout.IndexOfAny(['\r', '\n', '"'], start);
        var message = (end < 0 ? stdout[start..] : stdout[start..end]).Trim();
        return message.Length > 0 ? message : null;
    }

    #endregion

    #region Tools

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

    #endregion
}
