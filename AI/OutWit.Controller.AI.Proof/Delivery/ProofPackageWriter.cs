using System.IO.Compression;
using MemoryPack;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// Writes a package blob into a file, one frame at a time, from any thread. The file is a package once
/// <see cref="Complete"/> has returned.
/// </summary>
internal sealed class ProofPackageWriter : IDisposable
{
    #region Fields

    private readonly object m_lock = new();
    private readonly FileStream m_file;
    private readonly BrotliStream m_stream;
    private bool m_closed;

    #endregion

    #region Constructors

    /// <summary>
    /// Opens the file, anew.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="kind">What its frames are.</param>
    /// <exception cref="IOException">The file could not be made.</exception>
    public ProofPackageWriter(string path, ProofPackageKind kind)
    {
        Path = path;
        m_file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        ProofPackageCodec.WriteHeader(m_file, kind);
        m_stream = ProofPackageCodec.Compressing(m_file);
    }

    #endregion

    #region Functions

    /// <summary>Writes a package of frames in one call.</summary>
    /// <typeparam name="T">What a frame is.</typeparam>
    /// <param name="path">The file, made anew.</param>
    /// <param name="kind">What the frames are.</param>
    /// <param name="frames">The frames.</param>
    /// <exception cref="IOException">The file could not be written.</exception>
    public static void Write<T>(string path, ProofPackageKind kind, IEnumerable<T> frames) where T : class
    {
        using var writer = new ProofPackageWriter(path, kind);
        foreach (var frame in frames)
            writer.Add(frame);

        writer.Complete();
    }

    /// <summary>Writes one frame.</summary>
    /// <typeparam name="T">What a frame is.</typeparam>
    /// <param name="frame">The frame.</param>
    /// <exception cref="IOException">The file could not be written.</exception>
    public void Add<T>(T frame) where T : class
    {
        var image = MemoryPackSerializer.Serialize(frame);
        lock (m_lock)
        {
            ProofPackageCodec.WriteFrame(m_stream, image);
            Count++;
        }
    }

    /// <summary>Ends the package: the file is whole.</summary>
    /// <exception cref="IOException">The file could not be written.</exception>
    public void Complete()
    {
        Dispose();
    }

    /// <summary>Closes the file.</summary>
    public void Dispose()
    {
        lock (m_lock)
        {
            if (m_closed)
                return;

            m_closed = true;
            m_stream.Dispose();
            m_file.Dispose();
        }
    }

    #endregion

    #region Properties

    /// <summary>The file.</summary>
    public string Path { get; }

    /// <summary>The frames written.</summary>
    public int Count { get; private set; }

    #endregion
}
