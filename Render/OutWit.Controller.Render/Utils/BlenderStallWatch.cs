using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// Decides when a Blender has stopped working without ending: it prints nothing <b>and</b> uses no processor time,
/// tick after tick, for <see cref="Limit"/>. Neither sign is enough by itself. A render is silent for as long as one
/// step of it lasts, but it computes meanwhile: on a build server of four cores the denoiser of one large frame printed
/// nothing for almost three minutes and kept all four busy; on a slow machine it may be an hour. A render on a GPU may
/// leave the processor idle, but it reports its samples, or the kernels it loads: the first render on a Metal GPU waits
/// idle while the system compiles them, for more than three minutes between two lines on a virtual Mac. Ending an honest
/// render is worse than waiting for one that hangs, so whatever cannot be read counts as work.
/// <para>
/// Time is counted in ticks, never read from a clock: a machine that slept for a night has missed ticks, not been
/// idle.
/// </para>
/// </summary>
internal sealed class BlenderStallWatch
{
    #region Constants

    /// <summary>
    /// How long a Blender may print nothing and use no processor time.
    /// </summary>
    public static readonly TimeSpan DEFAULT_LIMIT = TimeSpan.FromMinutes(20);

    /// <summary>
    /// The same for an engine other than Cycles: it reports only some of its samples, and renders them on the GPU alone.
    /// </summary>
    public static readonly TimeSpan OTHER_ENGINES_LIMIT = TimeSpan.FromMinutes(60);

    /// <summary>
    /// How often it is looked at.
    /// </summary>
    public static readonly TimeSpan DEFAULT_INTERVAL = TimeSpan.FromSeconds(15);

    /// <summary>
    /// The share of one core below which a process counts as idle: what its waiting threads take.
    /// </summary>
    public const double IDLE_SHARE = 0.02;

    #endregion

    #region Fields

    private TimeSpan? m_processorTime;

    private TimeSpan m_idle;

    #endregion

    #region Constructors

    /// <summary>
    /// A watch.
    /// </summary>
    /// <param name="limit">How long a process may be silent and idle; null for <see cref="DEFAULT_LIMIT"/>.</param>
    /// <param name="interval">How often it is looked at; null for <see cref="DEFAULT_INTERVAL"/>.</param>
    public BlenderStallWatch(TimeSpan? limit = null, TimeSpan? interval = null)
    {
        Limit = limit ?? DEFAULT_LIMIT;
        Interval = interval ?? DEFAULT_INTERVAL;
    }

    #endregion

    #region Functions

    /// <summary>
    /// The watch of a render.
    /// </summary>
    /// <param name="engine">The engine that renders.</param>
    /// <returns>The watch, with the engine's limit.</returns>
    public static BlenderStallWatch For(RenderEngine engine)
    {
        return new BlenderStallWatch(engine == RenderEngine.Cycles ? DEFAULT_LIMIT : OTHER_ENGINES_LIMIT);
    }

    /// <summary>
    /// One look at the process, an <see cref="Interval"/> after the last.
    /// </summary>
    /// <param name="printed">Whether it printed anything since the last look.</param>
    /// <param name="processorTime">The processor time it has used so far; null when that cannot be read.</param>
    /// <returns>True when it has been silent and idle for <see cref="Limit"/>.</returns>
    public bool Look(bool printed, TimeSpan? processorTime)
    {
        var known = processorTime != null && m_processorTime != null;
        var worked = !known || processorTime!.Value - m_processorTime!.Value > Interval * IDLE_SHARE;
        m_processorTime = processorTime;

        m_idle = printed || worked ? TimeSpan.Zero : m_idle + Interval;
        return m_idle >= Limit;
    }

    #endregion

    #region Properties

    /// <summary>
    /// How long a process may be silent and idle.
    /// </summary>
    public TimeSpan Limit { get; }

    /// <summary>
    /// How often it is looked at.
    /// </summary>
    public TimeSpan Interval { get; }

    #endregion
}
