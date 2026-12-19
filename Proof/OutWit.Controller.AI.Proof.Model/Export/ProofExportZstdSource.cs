using ZstdSharp;
using ZstdSharp.Unsafe;

namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// An export that arrives compressed with zstd, decompressed as it is read. A compressed form
/// the decoder cannot read (it is no zstd, it is damaged, it ends inside a frame, or it asks for
/// a window above the limit) is the export's fault: the stream ends there, and
/// <see cref="Damaged"/> says why, so that the pre-check refuses the export instead of throwing.
/// </summary>
internal sealed class ProofExportZstdSource : Stream
{
    #region Fields

    private readonly ProofExportBytes m_compressed;
    private readonly DecompressionStream m_decoder;

    #endregion

    #region Constructors

    /// <summary>
    /// Starts decompressing.
    /// </summary>
    /// <param name="compressed">The compressed form, as it is read.</param>
    public ProofExportZstdSource(ProofExportBytes compressed)
    {
        m_compressed = compressed;
        m_decoder = new DecompressionStream(compressed, checkEndOfStream: true, leaveOpen: true);
        m_decoder.SetParameter(ZSTD_dParameter.ZSTD_d_windowLogMax, ProofExportLimits.ZSTD_WINDOW_LOG);
    }

    #endregion

    #region Stream

    /// <inheritdoc />
    public override int Read(Span<byte> buffer)
    {
        if (Damaged)
            return 0;

        try
        {
            return m_decoder.Read(buffer);
        }
        catch (ZstdException)
        {
            Damaged = true;
            return 0;
        }
        catch (EndOfStreamException) when (!m_compressed.Failed)
        {
            Damaged = true;
            return 0;
        }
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
            m_decoder.Dispose();

        base.Dispose(disposing);
    }

    #endregion

    #region Properties

    /// <summary>Whether the decoder refused the compressed form: the stream ended there.</summary>
    public bool Damaged { get; private set; }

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
