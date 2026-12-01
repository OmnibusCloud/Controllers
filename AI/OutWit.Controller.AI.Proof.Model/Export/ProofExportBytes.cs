using System.Security.Cryptography;

namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// The bytes of a stream as the pre-check reads them: counted, hashed with SHA-256, and held to
/// a ceiling that is found while reading, before anything past it is taken. A read gives as many
/// bytes as were asked for unless the stream ends, whatever pieces the stream itself comes in:
/// so everything behind it sees the same blocks on every machine. The reader's cancellation is
/// looked at on every read, and its progress is told after every read.
/// <para>
/// The stream behind it is the caller's and is not closed. What that stream throws is not about
/// the export, and is passed on as it is.
/// </para>
/// </summary>
internal sealed class ProofExportBytes : Stream
{
    #region Constants

    private const int DRAIN_BYTES = 64 * 1024;

    #endregion

    #region Fields

    private readonly Stream m_inner;
    private readonly long m_ceiling;
    private readonly Action<long>? m_progress;
    private readonly CancellationToken m_cancellation;
    private readonly IncrementalHash m_hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    #endregion

    #region Constructors

    /// <summary>
    /// Starts reading a stream.
    /// </summary>
    /// <param name="inner">The stream.</param>
    /// <param name="ceiling">The most bytes taken from it.</param>
    /// <param name="progress">Told the bytes read so far, after every read; null: nobody is told.</param>
    /// <param name="cancellation">Ends the reading.</param>
    public ProofExportBytes(Stream inner, long ceiling, Action<long>? progress, CancellationToken cancellation)
    {
        m_inner = inner;
        m_ceiling = ceiling;
        m_progress = progress;
        m_cancellation = cancellation;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads on to the end of the stream, or to the ceiling, and keeps nothing of it: for the
    /// count and the digest of a stream nobody reads any further.
    /// </summary>
    public void Drain()
    {
        if (Ended || Over)
            return;

        var buffer = new byte[DRAIN_BYTES];
        while (!Ended && !Over)
            _ = Read(buffer);
    }

    /// <summary>
    /// The SHA-256 of the bytes read so far.
    /// </summary>
    /// <returns>64 lower-case hexadecimal digits.</returns>
    public string Digest()
    {
        return Convert.ToHexStringLower(m_hash.GetCurrentHash());
    }

    #endregion

    #region Stream

    /// <inheritdoc />
    public override int Read(Span<byte> buffer)
    {
        m_cancellation.ThrowIfCancellationRequested();
        if (Ended || Over)
            return 0;

        var total = 0;
        while (total < buffer.Length)
        {
            var room = (int)Math.Min(buffer.Length - total, m_ceiling - Count);
            var read = room > 0 ? ReadInner(buffer.Slice(total, room)) : ReadPast();
            if (read == 0)
                break;

            m_hash.AppendData(buffer.Slice(total, read));
            total += read;
            Count += read;
        }

        if (total > 0)
            m_progress?.Invoke(Count);

        return total;
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            m_hash.Dispose();

        base.Dispose(disposing);
    }

    #endregion

    #region Tools

    private int ReadInner(Span<byte> buffer)
    {
        try
        {
            var read = m_inner.Read(buffer);
            if (read == 0)
                Ended = true;

            return read;
        }
        catch
        {
            Failed = true;
            throw;
        }
    }

    /// <summary>At the ceiling: looks whether the stream has a byte more, which nobody is given.</summary>
    private int ReadPast()
    {
        Span<byte> one = stackalloc byte[1];
        if (ReadInner(one) > 0)
            Over = true;

        return 0;
    }

    #endregion

    #region Properties

    /// <summary>The bytes read so far.</summary>
    public long Count { get; private set; }

    /// <summary>Whether the stream ended, at or below the ceiling.</summary>
    public bool Ended { get; private set; }

    /// <summary>Whether the stream has more bytes than the ceiling: reading stopped there.</summary>
    public bool Over { get; private set; }

    /// <summary>Whether the stream behind this one threw while it was read.</summary>
    public bool Failed { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => Count;
        set => throw new NotSupportedException();
    }

    #endregion
}
