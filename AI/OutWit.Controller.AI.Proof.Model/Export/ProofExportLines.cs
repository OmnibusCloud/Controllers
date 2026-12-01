namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// Cuts a stream into lines at its line feeds, one at a time, in a buffer that never holds more
/// than the longest line allowed and a block beside it. A line is handed out as the bytes of
/// the buffer, good until the next line is asked for.
/// </summary>
internal sealed class ProofExportLines
{
    #region Constants

    private const byte LINE_FEED = (byte)'\n';

    /// <summary>The buffer a stream starts with: enough for a short export, and no large allocation.</summary>
    private const int FIRST_BYTES = 64 * 1024;

    /// <summary>The buffer a long stream is read with.</summary>
    private const int BLOCK_BYTES = 1024 * 1024;

    /// <summary>A stream is long once this many of its first buffers were read.</summary>
    private const int LONG_AFTER_BUFFERS = 8;

    #endregion

    #region Fields

    private readonly Stream m_stream;
    private readonly int m_maxLine;

    private byte[] m_buffer = new byte[FIRST_BYTES];
    private int m_start;
    private int m_scan;
    private int m_end;
    private long m_read;
    private bool m_ended;

    #endregion

    #region Constructors

    /// <summary>
    /// Starts reading a stream.
    /// </summary>
    /// <param name="stream">The export's bytes.</param>
    /// <param name="maxLine">The longest line allowed, in bytes without its line break.</param>
    public ProofExportLines(Stream stream, int maxLine)
    {
        m_stream = stream;
        m_maxLine = maxLine;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads the next line.
    /// </summary>
    /// <param name="line">The line without its line feed; good until the next call.</param>
    /// <returns>
    /// False when there is no further line: the stream ended, or the next line is longer than
    /// allowed (<see cref="TooLong"/>) and was not read.
    /// </returns>
    public bool Next(out ReadOnlySpan<byte> line)
    {
        line = default;
        if (TooLong)
            return false;

        while (true)
        {
            var feed = m_buffer.AsSpan(m_scan, m_end - m_scan).IndexOf(LINE_FEED);
            if (feed >= 0)
            {
                var stop = m_scan + feed;
                if (stop - m_start > m_maxLine)
                    break;

                line = Take(stop);
                m_start = stop + 1;
                m_scan = m_start;
                return true;
            }

            if (m_end - m_start > m_maxLine)
                break;

            if (m_ended)
            {
                if (m_end == m_start)
                    return false;

                line = Take(m_end);
                m_start = m_end;
                m_scan = m_end;
                Cut = true;
                return true;
            }

            Fill();
        }

        TooLong = true;
        return false;
    }

    private ReadOnlySpan<byte> Take(int stop)
    {
        Longest = Math.Max(Longest, stop - m_start);
        return m_buffer.AsSpan(m_start, stop - m_start);
    }

    /// <summary>Moves what is left of the line being read to the buffer's start, and reads more behind it.</summary>
    private void Fill()
    {
        m_scan = m_end - m_start;
        if (m_start > 0)
        {
            Buffer.BlockCopy(m_buffer, m_start, m_buffer, 0, m_end - m_start);
            m_end -= m_start;
            m_start = 0;
        }

        if (m_end == m_buffer.Length)
            Grow(Math.Min((long)m_buffer.Length * 2, (long)m_maxLine + FIRST_BYTES));
        else if (m_buffer.Length < BLOCK_BYTES && m_read >= (long)m_buffer.Length * LONG_AFTER_BUFFERS)
            Grow(BLOCK_BYTES);

        var read = m_stream.Read(m_buffer, m_end, m_buffer.Length - m_end);
        if (read == 0)
            m_ended = true;

        m_end += read;
        m_read += read;
    }

    private void Grow(long length)
    {
        var larger = new byte[length];
        Buffer.BlockCopy(m_buffer, 0, larger, 0, m_end);
        m_buffer = larger;
    }

    #endregion

    #region Properties

    /// <summary>Whether the next line is longer than allowed: reading stopped at it.</summary>
    public bool TooLong { get; private set; }

    /// <summary>Whether the last line handed out ended with the stream and not with a line feed.</summary>
    public bool Cut { get; private set; }

    /// <summary>The longest line handed out, in bytes.</summary>
    public int Longest { get; private set; }

    #endregion
}
