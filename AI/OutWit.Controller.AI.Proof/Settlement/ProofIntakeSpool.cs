using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The file the server keeps the rows of a fan-out in while it reads the results: each row goes there as it is
/// read and is read back once, when the records are written in their order. The rows of a fan-out are never
/// together in memory. A package that is refused at whichever row leaves the file as long as it was before it
/// (<see cref="Rewind"/>). What the file throws is the server's own failure and no package's.
/// </summary>
internal sealed class ProofIntakeSpool : IDisposable
{
    #region Fields

    private readonly string m_path;

    private readonly FileStream m_file;

    private bool m_disposed;

    #endregion

    #region Constructors

    /// <summary>
    /// Opens a spool.
    /// </summary>
    /// <param name="folder">A folder of the caller's own; the file is made in it and removed with the spool.</param>
    /// <exception cref="IOException">The file could not be made.</exception>
    public ProofIntakeSpool(string folder)
    {
        m_path = Path.Combine(folder, $"{Guid.NewGuid():N}.rows");
        m_file = new FileStream(m_path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
    }

    #endregion

    #region Functions

    /// <summary>Appends bytes.</summary>
    /// <param name="image">The bytes.</param>
    /// <returns>Where they begin.</returns>
    /// <exception cref="IOException">The file could not be written.</exception>
    public long Append(byte[] image)
    {
        var offset = Length;
        if (m_file.Position != offset)
            m_file.Position = offset;

        m_file.Write(image);
        Length += image.Length;
        return offset;
    }

    /// <summary>Reads bytes back.</summary>
    /// <param name="offset">Where they begin.</param>
    /// <param name="length">How many there are.</param>
    /// <returns>The bytes.</returns>
    /// <exception cref="IOException">The file could not be read.</exception>
    public byte[] Read(long offset, int length)
    {
        var image = new byte[length];
        m_file.Position = offset;
        m_file.ReadExactly(image);
        return image;
    }

    /// <summary>Cuts the file back to a length it had.</summary>
    /// <param name="length">The length.</param>
    /// <exception cref="IOException">The file could not be cut.</exception>
    public void Rewind(long length)
    {
        if (length == Length)
            return;

        m_file.SetLength(length);
        Length = length;
    }

    #endregion

    #region IDisposable

    /// <summary>Closes and removes the file.</summary>
    public void Dispose()
    {
        if (m_disposed)
            return;

        m_disposed = true;
        m_file.Dispose();
        ProofNodeFolders.RemoveFile(m_path);
    }

    #endregion

    #region Properties

    /// <summary>The bytes kept.</summary>
    public long Length { get; private set; }

    #endregion
}
