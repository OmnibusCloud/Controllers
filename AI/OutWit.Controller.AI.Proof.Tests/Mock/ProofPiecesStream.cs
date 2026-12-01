namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// A stream that cannot seek and hands its bytes out in pieces: of sizes drawn from a seed (as a
/// network does), or made on the way by a generator (for an export too large to hold). It
/// counts what was asked of it, can throw at a byte, and says whether it was closed.
/// </summary>
internal sealed class ProofPiecesStream : Stream
{
    #region Fields

    private readonly IEnumerator<ReadOnlyMemory<byte>> m_pieces;
    private readonly Random? m_random;
    private readonly int m_mostBytes;

    private ReadOnlyMemory<byte> m_piece;

    #endregion

    #region Constructors

    /// <summary>
    /// A stream over bytes, read in pieces of random sizes.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <param name="seed">The seed of the sizes.</param>
    /// <param name="mostBytes">The largest piece.</param>
    public ProofPiecesStream(byte[] bytes, int seed, int mostBytes = 97)
        : this([bytes])
    {
        m_random = new Random(seed);
        m_mostBytes = mostBytes;
    }

    /// <summary>
    /// A stream over pieces made as they are read.
    /// </summary>
    /// <param name="pieces">The pieces, in order.</param>
    public ProofPiecesStream(IEnumerable<ReadOnlyMemory<byte>> pieces)
    {
        m_pieces = pieces.GetEnumerator();
    }

    #endregion

    #region Stream

    /// <inheritdoc />
    public override int Read(Span<byte> buffer)
    {
        Reads++;
        if (FailAt >= 0 && BytesRead >= FailAt)
            throw new IOException("the stream broke");

        while (m_piece.IsEmpty)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var more = m_pieces.MoveNext();
            Allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            if (!more)
                return 0;

            m_piece = m_pieces.Current;
        }

        var most = m_random == null ? buffer.Length : Math.Min(buffer.Length, 1 + m_random.Next(m_mostBytes));
        var count = Math.Min(most, m_piece.Length);
        m_piece.Span[..count].CopyTo(buffer);
        m_piece = m_piece[count..];
        BytesRead += count;
        return count;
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
        Closed = true;
        base.Dispose(disposing);
    }

    #endregion

    #region Properties

    /// <summary>The bytes handed out so far.</summary>
    public long BytesRead { get; private set; }

    /// <summary>How many times the stream was read.</summary>
    public int Reads { get; private set; }

    /// <summary>The bytes the stream allocated to make its pieces: what a test takes off a reader's allocation, which is measured on the same thread.</summary>
    public long Allocated { get; private set; }

    /// <summary>The stream throws once this many bytes were handed out; below 0: never.</summary>
    public long FailAt { get; init; } = -1;

    /// <summary>Whether the stream was closed.</summary>
    public bool Closed { get; private set; }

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
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    #endregion
}
