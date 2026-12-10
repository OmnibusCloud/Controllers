namespace OutWit.Controller.AI.Vision.Spike.Labels;

/// <summary>
/// The runs, pixel count and box of one object while a mask is read column-major.
/// </summary>
internal sealed class RleBuilder
{
    #region Fields

    private readonly List<uint> m_runs = [];

    private long m_lastChange;

    private long m_pixels;

    private int m_minX = int.MaxValue;

    private int m_minY = int.MaxValue;

    private int m_maxX = -1;

    private int m_maxY = -1;

    #endregion

    #region Constructors

    public RleBuilder(int value)
    {
        Value = value;
    }

    #endregion

    #region Functions

    /// <summary>
    /// The object starts at this column-major position: the background run before it ends.
    /// </summary>
    public void Enter(long position)
    {
        m_runs.Add(checked((uint)(position - m_lastChange)));
        m_lastChange = position;
    }

    /// <summary>
    /// The object ends at this position: its run ends.
    /// </summary>
    public void Exit(long position)
    {
        m_runs.Add(checked((uint)(position - m_lastChange)));
        m_lastChange = position;
    }

    public void Add(int x, int y)
    {
        m_pixels++;
        if (x < m_minX)
            m_minX = x;
        if (x > m_maxX)
            m_maxX = x;
        if (y < m_minY)
            m_minY = y;
        if (y > m_maxY)
            m_maxY = y;
    }

    /// <summary>
    /// The last run, up to the end of the frame, and the object.
    /// </summary>
    /// <param name="end">The pixel count of the frame.</param>
    public RleObject Finish(long end)
    {
        var runs = new List<uint>(m_runs) { checked((uint)(end - m_lastChange)) };
        return new RleObject
        {
            Value = Value,
            Pixels = m_pixels,
            Box = m_pixels == 0 ? [0, 0, 0, 0] : [m_minX, m_minY, m_maxX - m_minX + 1, m_maxY - m_minY + 1],
            Runs = runs,
            Counts = RleEncoder.ToCompressedString(runs)
        };
    }

    #endregion

    #region Properties

    public int Value { get; }

    #endregion
}
