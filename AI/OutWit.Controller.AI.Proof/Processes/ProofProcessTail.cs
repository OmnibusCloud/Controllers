using System.Text;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// Reads a program's standard error to its end and keeps only its last characters: what a
/// program that crashed said last, for the diagnostics, in a bounded memory.
/// </summary>
internal sealed class ProofProcessTail
{
    #region Constants

    private const int CHUNK = 16 << 10;

    #endregion

    #region Fields

    private readonly int m_keep;
    private readonly StringBuilder m_text = new();

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a reader that keeps the last characters of a stream.
    /// </summary>
    /// <param name="keep">How many characters to keep.</param>
    public ProofProcessTail(int keep)
    {
        m_keep = Math.Max(0, keep);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads the stream to its end. An error of the stream ends the reading as its end does.
    /// </summary>
    /// <param name="stream">The stream.</param>
    public void Pump(Stream stream)
    {
        var buffer = new byte[CHUNK];
        var decoder = Encoding.UTF8.GetDecoder();
        var chars = new char[Encoding.UTF8.GetMaxCharCount(CHUNK)];
        try
        {
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                var count = decoder.GetChars(buffer, 0, read, chars, 0);
                lock (m_text)
                {
                    m_text.Append(chars, 0, count);
                    if (m_text.Length > m_keep * 2 + CHUNK)
                        m_text.Remove(0, m_text.Length - m_keep);
                }
            }
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    #endregion

    #region Properties

    /// <summary>The last characters read.</summary>
    public string Text
    {
        get
        {
            lock (m_text)
                return m_text.Length <= m_keep ? m_text.ToString() : m_text.ToString(m_text.Length - m_keep, m_keep);
        }
    }

    #endregion
}
