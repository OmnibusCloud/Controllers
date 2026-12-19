using System.Security.Cryptography;

namespace OutWit.Controller.AI.Proof.Model.ItemSet;

/// <summary>
/// Reads an item set a line at a time from a stream, so a set is as large as its stream and not as
/// large as memory: one line is held, never the set. A line ends at a line feed, with or without a
/// carriage return before it; the last line needs no line end. A blank line (spaces, tabs, carriage
/// returns) is passed over and still counts in the numbering, a byte order mark before the first line
/// is no part of it, and a line longer than a line may be is passed over without being kept and
/// reported as too long.
/// <para>
/// <b>The bytes a set is stated with.</b> <see cref="BytesTaken"/> and <see cref="DigestTaken"/>
/// speak of the lines that were taken: the mark, the blank lines and every line the reader took
/// (<see cref="Take"/>), with their line ends. A line the set is cut at is never among them: it is
/// read and not taken, or the set's bound lies inside it and the rest is not read. So of a set read
/// to its end they are the file's own size and SHA-256, and of a set cut at a limit they are those of
/// the part before the row that crossed it.
/// </para>
/// </summary>
internal sealed class ProofItemSetLines : IDisposable
{
    #region Constants

    private const int READ_BUFFER_BYTES = 128 * 1024;
    private const int FIRST_LINE_BYTES = 16 * 1024;
    private const byte LINE_FEED = (byte)'\n';
    private const byte CARRIAGE_RETURN = (byte)'\r';

    private static readonly byte[] BYTE_ORDER_MARK = [0xEF, 0xBB, 0xBF];
    private static readonly byte[] LINE_END = [LINE_FEED];

    #endregion

    #region Fields

    private readonly Stream m_stream;
    private readonly int m_maxLineBytes;
    private readonly long m_maxSetBytes;
    private readonly IncrementalHash m_hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private readonly byte[] m_buffer = new byte[READ_BUFFER_BYTES];
    private byte[] m_line = new byte[FIRST_LINE_BYTES];
    private byte[]? m_digestBefore;
    private int m_buffered;
    private int m_position;
    private int m_kept;
    private long m_pending;
    private bool m_hasLineFeed;
    private bool m_started;
    private bool m_ended;

    #endregion

    #region Constructors

    /// <summary>
    /// Creates a reader of an item set's lines.
    /// </summary>
    /// <param name="stream">The set, at its start; the caller owns it.</param>
    /// <param name="maxLineBytes">The most bytes a line may have, its line end not counted.</param>
    /// <param name="maxSetBytes">The most bytes the set may have, every byte counted.</param>
    public ProofItemSetLines(Stream stream, int maxLineBytes, long maxSetBytes)
    {
        m_stream = stream;
        m_maxLineBytes = maxLineBytes;
        m_maxSetBytes = maxSetBytes;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Moves to the next line that is not blank, or to the line at which the set passes its bound.
    /// </summary>
    /// <returns>False when the set has no more lines.</returns>
    /// <exception cref="IOException">The stream could not be read.</exception>
    public bool MoveNext()
    {
        while (!m_ended)
        {
            ReadLine();
            if (PastBound || TooLong)
                return true;

            if (!IsBlank())
                return true;

            Take();
        }

        return false;
    }

    /// <summary>Takes the current line into <see cref="BytesTaken"/> and <see cref="DigestTaken"/>.</summary>
    public void Take()
    {
        // The bytes of a line that was too long to keep went into the digest as they were read.
        if (m_digestBefore == null)
            AddKept();

        m_digestBefore = null;
        BytesTaken += m_pending;
        m_pending = 0;
    }

    /// <summary>The SHA-256 of the lines taken.</summary>
    /// <returns>64 lower-case hexadecimal digits.</returns>
    public string DigestTaken()
    {
        return Convert.ToHexStringLower(m_digestBefore ?? m_hash.GetCurrentHash());
    }

    /// <inheritdoc />
    public void Dispose()
    {
        m_hash.Dispose();
    }

    #endregion

    #region Tools

    private void ReadLine()
    {
        m_kept = 0;
        m_pending = 0;
        m_hasLineFeed = false;
        TooLong = false;
        Number++;

        while (!m_hasLineFeed)
        {
            if (m_position == m_buffered && !Fill())
            {
                m_ended = true;
                break;
            }

            var chunk = m_buffer.AsSpan(m_position, m_buffered - m_position);
            var end = chunk.IndexOf(LINE_FEED);
            var bytes = end < 0 ? chunk : chunk[..(end + 1)];

            // The set passes its bound inside this line: nothing more of it is read, and nothing of
            // this line is a row.
            if (bytes.Length > m_maxSetBytes - BytesTaken - m_pending)
            {
                PastBound = true;
                m_ended = true;
                return;
            }

            m_hasLineFeed = end >= 0;
            Keep(m_hasLineFeed ? bytes[..end] : bytes);
            m_position += bytes.Length;
            m_pending += bytes.Length;
        }

        if (!TooLong && LineLength() > m_maxLineBytes)
            PassOver();

        if (TooLong && m_hasLineFeed)
            m_hash.AppendData(LINE_END);
    }

    private void Keep(ReadOnlySpan<byte> bytes)
    {
        // One byte more than a line may have is kept: it may be the carriage return of the line end.
        if (!TooLong && m_kept + (long)bytes.Length > m_maxLineBytes + 1L)
            PassOver();

        if (TooLong)
        {
            m_hash.AppendData(bytes);
            return;
        }

        if (m_kept + bytes.Length > m_line.Length)
            Array.Resize(ref m_line, (int)Math.Min(m_maxLineBytes + 1L, Math.Max(m_line.Length * 2L, m_kept + (long)bytes.Length)));

        bytes.CopyTo(m_line.AsSpan(m_kept));
        m_kept += bytes.Length;
    }

    /// <summary>
    /// The current line is longer than a line may be: nothing of it is kept. The digest before it is,
    /// should the set pass its bound inside the line; the line's own bytes go into the hash from here on.
    /// </summary>
    private void PassOver()
    {
        TooLong = true;
        m_digestBefore = m_hash.GetCurrentHash();
        m_hash.AppendData(m_line.AsSpan(0, m_kept));
        m_kept = 0;
    }

    private void AddKept()
    {
        m_hash.AppendData(m_line.AsSpan(0, m_kept));
        if (m_hasLineFeed)
            m_hash.AppendData(LINE_END);
    }

    private bool Fill()
    {
        if (!m_started)
        {
            m_started = true;
            return FillStart();
        }

        m_buffered = m_stream.Read(m_buffer, 0, m_buffer.Length);
        m_position = 0;
        return m_buffered > 0;
    }

    /// <summary>
    /// The first bytes of the stream, without the mark an editor may have put before the first line. A
    /// stream may give its bytes one at a time: the start is read until the mark is there, or cannot be.
    /// </summary>
    private bool FillStart()
    {
        m_buffered = 0;
        m_position = 0;

        while (m_buffered < BYTE_ORDER_MARK.Length)
        {
            var more = m_stream.Read(m_buffer, m_buffered, m_buffer.Length - m_buffered);
            if (more == 0)
                break;

            m_buffered += more;
        }

        if (!m_buffer.AsSpan(0, m_buffered).StartsWith(BYTE_ORDER_MARK))
            return m_buffered > 0;

        m_hash.AppendData(BYTE_ORDER_MARK);
        BytesTaken += BYTE_ORDER_MARK.Length;
        m_position = BYTE_ORDER_MARK.Length;
        return m_position < m_buffered || Fill();
    }

    private bool IsBlank()
    {
        return Line.IndexOfAnyExcept((byte)' ', (byte)'\t', CARRIAGE_RETURN) < 0;
    }

    /// <summary>
    /// The length of the line without its line end. The carriage return before a line feed is no part
    /// of the line and does not count towards its length, so a file is held to the same limit whichever
    /// way it ends its lines.
    /// </summary>
    private int LineLength()
    {
        return m_hasLineFeed && m_kept > 0 && m_line[m_kept - 1] == CARRIAGE_RETURN ? m_kept - 1 : m_kept;
    }

    #endregion

    #region Properties

    /// <summary>The number of the current line, from 1, blank lines counted.</summary>
    public long Number { get; private set; }

    /// <summary>Whether the current line is longer than a line may be; its bytes were not kept.</summary>
    public bool TooLong { get; private set; }

    /// <summary>
    /// Whether the set passes its bound in bytes inside the current line: the rest of it was not read,
    /// and the set has no more lines.
    /// </summary>
    public bool PastBound { get; private set; }

    /// <summary>The current line's bytes without its line end, valid until the next move.</summary>
    public ReadOnlySpan<byte> Line => m_line.AsSpan(0, TooLong || PastBound ? 0 : LineLength());

    /// <summary>The bytes of the lines taken, with their line ends and the byte order mark. Never more than the set's bound.</summary>
    public long BytesTaken { get; private set; }

    #endregion
}
