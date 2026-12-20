namespace OutWit.Controller.Render.Utils;

/// <summary>
/// The rest a node gives a GPU that fails render after render: after <see cref="FAILURES"/> renders in a row that began
/// on it and ended on the CPU, the renders of the next <see cref="REST"/> start on the CPU; then one is tried on the GPU
/// again, and another failure starts another rest. A success ends it. Not safe for several threads by itself: the
/// device ladder's lock guards it.
/// </summary>
internal sealed class RenderGpuRest
{
    #region Constants

    /// <summary>
    /// The failed renders in a row that start a rest: one or two may be the scene's.
    /// </summary>
    public const int FAILURES = 3;

    /// <summary>
    /// How long it lasts: long against a chunk, short against a run.
    /// </summary>
    public static readonly TimeSpan REST = TimeSpan.FromMinutes(30);

    #endregion

    #region Fields

    private readonly TimeProvider m_clock;

    private int m_failures;

    private long? m_since;

    #endregion

    #region Constructors

    /// <summary>
    /// A GPU nothing is known against.
    /// </summary>
    /// <param name="clock">The clock; null for the system's.</param>
    public RenderGpuRest(TimeProvider? clock = null)
    {
        m_clock = clock ?? TimeProvider.System;
    }

    #endregion

    #region Functions

    /// <summary>
    /// A render began on the GPU and ended on the CPU.
    /// </summary>
    /// <returns>True when a rest starts with it.</returns>
    public bool Fail()
    {
        if (++m_failures < FAILURES || IsResting)
            return false;

        Begin();
        return true;
    }

    /// <summary>
    /// Starts a rest at once.
    /// </summary>
    public void Begin()
    {
        m_failures = Math.Max(m_failures, FAILURES);
        m_since = m_clock.GetTimestamp();
    }

    /// <summary>
    /// The GPU works, or is to be tried as if it did.
    /// </summary>
    public void End()
    {
        m_failures = 0;
        m_since = null;
    }

    #endregion

    #region Properties

    /// <summary>
    /// Whether renders start on the CPU now.
    /// </summary>
    public bool IsResting => m_since is { } since && m_clock.GetElapsedTime(since) < REST;

    #endregion
}
