using System.Text;

namespace OutWit.Controller.AI.Vision.Live.Leaks;

/// <summary>
/// The tool's output: every line is held to <see cref="VisionLiveLeaks"/> before it is printed. A
/// line that holds a machine's name, a node's id or a path of a machine is not printed: a loud line
/// says what kind of thing it held, and the count of such lines makes the run alarming. Lines are
/// cut at line feeds; a carriage return is dropped, so the same line is held on every platform.
/// </summary>
internal sealed class VisionLiveGuard : TextWriter
{
    #region Constants

    /// <summary>How a line that a lab must not miss starts.</summary>
    public const string LOUD = "!!! ";

    #endregion

    #region Fields

    private readonly TextWriter m_inner;
    private readonly VisionLiveLeaks m_leaks;
    private readonly StringBuilder m_line = new();
    private readonly object m_lock = new();
    private int m_withheld;

    #endregion

    #region Constructors

    /// <summary>
    /// Wraps an output.
    /// </summary>
    /// <param name="inner">Where the lines that hold nothing go.</param>
    /// <param name="leaks">The rule.</param>
    public VisionLiveGuard(TextWriter inner, VisionLiveLeaks leaks)
    {
        m_inner = inner;
        m_leaks = leaks;
    }

    #endregion

    #region Functions

    /// <inheritdoc/>
    public override void Write(char value)
    {
        lock (m_lock)
            Take(value);
    }

    /// <inheritdoc/>
    public override void Write(string? value)
    {
        if (value == null)
            return;

        lock (m_lock)
        {
            foreach (var character in value)
                Take(character);
        }
    }

    /// <inheritdoc/>
    public override void WriteLine(string? value)
    {
        lock (m_lock)
        {
            foreach (var character in value ?? "")
                Take(character);

            Emit();
        }
    }

    /// <inheritdoc/>
    public override void WriteLine()
    {
        lock (m_lock)
            Emit();
    }

    /// <inheritdoc/>
    public override void Flush()
    {
        lock (m_lock)
        {
            if (m_line.Length > 0)
                Emit();

            m_inner.Flush();
        }
    }

    #endregion

    #region Tools

    private void Take(char character)
    {
        switch (character)
        {
            case '\n':
                Emit();
                break;
            case '\r':
                break;
            default:
                m_line.Append(character);
                break;
        }
    }

    private void Emit()
    {
        var line = m_line.ToString();
        m_line.Clear();
        if (m_leaks.Find(line) is not { } kind)
        {
            m_inner.WriteLine(line);
            return;
        }

        m_withheld++;
        m_inner.WriteLine($"{LOUD}LEAK: a line the tool was to print holds {kind}; it is not printed");
    }

    #endregion

    #region Properties

    /// <inheritdoc/>
    public override Encoding Encoding => m_inner.Encoding;

    /// <summary>The lines that were not printed, for what they held.</summary>
    public int Withheld
    {
        get
        {
            lock (m_lock)
                return m_withheld;
        }
    }

    #endregion
}
