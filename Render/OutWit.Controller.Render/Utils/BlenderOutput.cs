using System.Text;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// What one stream of a Blender process has printed so far. It is read as it arrives, so that a process that no
/// longer ends can still be read up to where it stopped, and so that a watch can tell whether anything came.
/// </summary>
internal sealed class BlenderOutput
{
    #region Constants

    private const int BUFFER_CHARS = 4096;

    #endregion

    #region Fields

    private readonly StringBuilder m_text = new();

    private bool m_printed;

    #endregion

    #region Functions

    /// <summary>
    /// Reads a stream to its end.
    /// </summary>
    /// <param name="reader">The stream.</param>
    /// <param name="onLine">Called with each line as it arrives; null for none. A callback that throws changes nothing.</param>
    /// <param name="cancellationToken">Ends the reading.</param>
    public async Task ReadAsync(StreamReader reader, Action<string>? onLine, CancellationToken cancellationToken)
    {
        if (onLine != null)
        {
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                Append(line + Environment.NewLine);
                try { onLine(line); }
                catch { /* progress is informational */ }
            }

            return;
        }

        var buffer = new char[BUFFER_CHARS];
        int read;
        while ((read = await reader.ReadAsync(buffer, cancellationToken)) > 0)
            Append(buffer.AsSpan(0, read));
    }

    /// <summary>
    /// Whether anything was printed since the last call.
    /// </summary>
    /// <returns>True when something was.</returns>
    public bool TakePrinted()
    {
        lock (m_text)
        {
            var printed = m_printed;
            m_printed = false;
            return printed;
        }
    }

    /// <summary>
    /// Everything printed so far.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString()
    {
        lock (m_text)
            return m_text.ToString();
    }

    private void Append(ReadOnlySpan<char> text)
    {
        lock (m_text)
        {
            m_text.Append(text);
            m_printed = true;
        }
    }

    #endregion
}
