namespace OutWit.Controller.Render.Tests.Mock;

/// <summary>
/// What <see cref="RenderTestBlender"/> does when it is asked to render on a device.
/// </summary>
internal enum RenderTestBlenderOutcome
{
    /// <summary>Renders every frame and exits with 0.</summary>
    Renders,

    /// <summary>Leaves a broken first frame and exits with an error.</summary>
    Crashes,

    /// <summary>Aborts before its output is flushed: no marker, an exit code of a signal.</summary>
    Aborts,

    /// <summary>Exits with an error, its standard error naming the memory.</summary>
    OutOfMemory,

    /// <summary>Exits with 0 and leaves the last frame without its files.</summary>
    LosesAFrame,

    /// <summary>Renders every frame, says that the device failed, and exits with 0.</summary>
    ReportsADeviceError,

    /// <summary>Stops working and is ended by the watch: its markers are there, its exit code is the watch's.</summary>
    Stalls,

    /// <summary>Ends before the render: the scene renders more than one view layer.</summary>
    RefusesLayers,

    /// <summary>Ends before the render: the scene did not take the device.</summary>
    RefusesDevice
}
