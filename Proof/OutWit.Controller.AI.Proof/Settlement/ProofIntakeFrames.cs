using System.IO.Compression;
using OutWit.Controller.AI.Proof.Delivery;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The frames of a result's blob, one at a time, held to what its rows may unpack to: a frame is never longer
/// than what is left of it, and its buffer grows with the bytes that arrive.
/// </summary>
internal sealed class ProofIntakeFrames : IDisposable
{
    #region Fields

    private readonly string m_path;

    private readonly ProofPackageKind m_kind;

    private FileStream? m_file;

    private BrotliStream? m_stream;

    private long m_left;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the reading of a blob; its file is opened with the first frame.
    /// </summary>
    /// <param name="path">Its file.</param>
    /// <param name="kind">What its frames must be.</param>
    /// <param name="bytes">The most bytes they may unpack to.</param>
    public ProofIntakeFrames(string path, ProofPackageKind kind, long bytes)
    {
        m_path = path;
        m_kind = kind;
        m_left = bytes;
    }

    #endregion

    #region Functions

    /// <summary>Reads the next frame.</summary>
    /// <returns>Its bytes; null at the end of the blob.</returns>
    /// <exception cref="InvalidDataException">The blob is no such package, is damaged, or holds more than it may.</exception>
    /// <exception cref="IOException">The file could not be opened.</exception>
    public byte[]? Next()
    {
        if (m_stream == null)
        {
            m_file = new FileStream(m_path, FileMode.Open, FileAccess.Read, FileShare.Read);
            ProofPackageCodec.ReadHeader(m_file, m_kind);
            m_stream = new BrotliStream(m_file, CompressionMode.Decompress, leaveOpen: true);
        }

        var frame = ProofPackageCodec.ReadFrame(m_stream, ProofIntakeBounds.FrameBytes(m_left));
        if (frame != null)
            m_left -= ProofPackageCodec.FRAME_HEAD_LENGTH + frame.Length;

        return frame;
    }

    #endregion

    #region IDisposable

    /// <summary>Closes the file.</summary>
    public void Dispose()
    {
        m_stream?.Dispose();
        m_file?.Dispose();
    }

    #endregion
}
