using System.Security.Cryptography;
using OutWit.Controller.AI.Vision.Model.Annotations;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// One pass over an images archive: a read-only stream over the archive's file that the checker reads through
/// (<see cref="VisionImageArchiveChecker"/>), and that computes the file's SHA-256 from the same bytes, in the file's
/// order, as they are read. The checker reads the end record and the central directory first, then every entry from
/// the start: the bytes read ahead of the digest are kept until the digest reaches them, so no byte is read from the
/// file twice. <see cref="Sha256"/> ends the pass, reading only what the checker left unread (all of an archive the
/// checker was not given, the rest of one it refused part way).
/// </summary>
internal sealed class VisionArchivePass : Stream
{
    #region Constants

    private const int BUFFER_BYTES = 81_920;

    #endregion

    #region Fields

    private readonly Stream m_file;

    private readonly IncrementalHash m_hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    private readonly List<(long Start, byte[] Bytes)> m_ahead = [];

    private long m_position;

    private long m_hashed;

    #endregion

    #region Constructors

    /// <summary>Starts a pass over an archive's file.</summary>
    /// <param name="file">The file: a stream that can seek, which the pass does not own.</param>
    public VisionArchivePass(Stream file)
    {
        m_file = file;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Ends the pass: the SHA-256 of the whole file, lowercase hex. The bytes the reading did not reach are read now,
    /// each once; those it read ahead of the digest are taken from what was kept.
    /// </summary>
    /// <returns>The file's SHA-256.</returns>
    /// <exception cref="EndOfStreamException">The file ended before its length.</exception>
    public string Sha256()
    {
        var length = m_file.Length;
        var buffer = new byte[BUFFER_BYTES];
        Absorb();
        while (m_hashed < length)
        {
            var next = m_ahead.Count == 0 ? length : Math.Min(length, m_ahead.Min(segment => segment.Start));
            m_file.Position = m_hashed;
            while (m_hashed < next)
            {
                var read = m_file.Read(buffer, 0, (int)Math.Min(buffer.Length, next - m_hashed));
                if (read == 0)
                    throw new EndOfStreamException("the archive ended before its length");

                BytesRead += read;
                m_hash.AppendData(buffer, 0, read);
                m_hashed += read;
            }

            Absorb();
        }

        return VisionLabelDigest.Hex(m_hash.GetHashAndReset());
    }

    #endregion

    #region Tools

    /// <summary>Takes bytes read at a place of the file: hashed when they meet the digest, kept when they lie ahead of it.</summary>
    private void Take(long start, ReadOnlySpan<byte> bytes)
    {
        var end = start + bytes.Length;
        if (bytes.Length == 0 || end <= m_hashed)
            return;

        if (start > m_hashed)
        {
            m_ahead.Add((start, bytes.ToArray()));
            return;
        }

        m_hash.AppendData(bytes[(int)(m_hashed - start)..]);
        m_hashed = end;
        Absorb();
    }

    /// <summary>Hashes every kept segment the digest has reached, in the file's order.</summary>
    private void Absorb()
    {
        while (m_ahead.FindIndex(segment => segment.Start <= m_hashed) is var index and >= 0)
        {
            var (start, bytes) = m_ahead[index];
            m_ahead.RemoveAt(index);
            var end = start + bytes.Length;
            if (end <= m_hashed)
                continue;

            m_hash.AppendData(bytes, (int)(m_hashed - start), (int)(end - m_hashed));
            m_hashed = end;
        }
    }

    #endregion

    #region Stream

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc />
    public override int Read(Span<byte> buffer)
    {
        m_file.Position = m_position;
        var read = m_file.Read(buffer);
        BytesRead += read;
        Take(m_position, buffer[..read]);
        m_position += read;
        return read;
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        Position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => m_position + offset,
            SeekOrigin.End => Length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        return m_position;
    }

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override void SetLength(long value)
    {
        throw new NotSupportedException("an archive's pass only reads");
    }

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException("an archive's pass only reads");
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            m_hash.Dispose();

        base.Dispose(disposing);
    }

    #endregion

    #region Properties

    /// <summary>The bytes read from the file so far.</summary>
    public long BytesRead { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanSeek => true;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => m_file.Length;

    /// <inheritdoc />
    public override long Position
    {
        get => m_position;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            m_position = value;
        }
    }

    #endregion
}
