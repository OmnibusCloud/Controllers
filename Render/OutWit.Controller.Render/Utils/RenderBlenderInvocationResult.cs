namespace OutWit.Controller.Render.Utils;

/// <summary>
/// Result of one Blender process invocation used by render fallback logic.
/// </summary>
internal sealed class RenderBlenderInvocationResult
{
    #region Properties

    public int ExitCode { get; set; }

    public string Stdout { get; set; } = string.Empty;

    public string Stderr { get; set; } = string.Empty;

    public RenderDevice? SelectedRenderBackend { get; set; }

    /// <summary>GPU backends Blender reported as available on this node (devices enumerated), regardless
    /// of which one was selected. Drives the smart device fallback's "try the next GPU backend" step.</summary>
    public IReadOnlyList<RenderDevice> AvailableGpuBackends { get; set; } = [];

    public string? SelectionMessage { get; set; }

    /// <summary>The <c>scene:field</c> list Blender printed when it could not switch a metadata field off
    /// (<see cref="BlenderStampScript.REFUSED_MARKER"/>); null when every field went off.</summary>
    public string? StampsRefused { get; set; }

    /// <summary>Whether Cycles said that a compute device failed (<see cref="BlenderInvocationParser.DEVICE_ERROR_MARKER"/>),
    /// which Blender may follow with an exit code of 0 and a frame that is black or half done.</summary>
    public bool DeviceFailed { get; set; }

    /// <summary>What the scene does not hold of what the render needs, when Blender was ended for it before it
    /// rendered (<see cref="OutWit.Controller.Render.Annotations.RenderAnnotatedCommandLine.REFUSED_MARKER"/>);
    /// null when there was no such refusal. Set by the render that asked for it: no device changes it.</summary>
    public string? ConfigurationRefused { get; set; }

    #endregion
}
