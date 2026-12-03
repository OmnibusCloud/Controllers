using MemoryPack;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// A file the host keeps what a fan-out will send in while it reads the set or the run's ledger: each entry is
/// appended as it is made, and read back by its place once all of them are known, which decides the packages. They
/// are never together in memory: what is, is where each begins.
/// </summary>
/// <typeparam name="T">What an entry is.</typeparam>
internal sealed class ProofEntrySpool<T> : IDisposable where T : class
{
    #region Fields

    private readonly List<long> m_places = [];
    private readonly string m_path;
    private readonly FileStream m_file;
    private long m_end;
    private bool m_disposed;

    #endregion

    #region Constructors

    /// <summary>
    /// Opens a spool.
    /// </summary>
    /// <param name="folder">A folder of the caller's own; the file is made in it and removed with the spool.</param>
    /// <exception cref="IOException">The file could not be made.</exception>
    public ProofEntrySpool(string folder)
    {
        m_path = Path.Combine(folder, $"{Guid.NewGuid():N}.spool");
        m_file = new FileStream(m_path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
    }

    #endregion

    #region Functions

    /// <summary>Appends an entry.</summary>
    /// <param name="entry">The entry as it travels.</param>
    /// <exception cref="IOException">The file could not be written.</exception>
    public void Append(T entry)
    {
        var image = MemoryPackSerializer.Serialize(entry);
        m_places.Add(m_end);
        if (m_file.Position != m_end)
            m_file.Position = m_end;

        ProofPackageCodec.WriteFrame(m_file, image);
        m_end += ProofPackageCodec.FRAME_HEAD_LENGTH + image.Length;
    }

    /// <summary>Reads an entry back.</summary>
    /// <param name="place">Its place among those appended, from 0.</param>
    /// <returns>The entry.</returns>
    /// <exception cref="InvalidDataException">The file is not what was written.</exception>
    public T Read(int place)
    {
        m_file.Position = m_places[place];
        var image = ProofPackageCodec.ReadFrame(m_file, ProofPackageCodec.MAX_ENTRY_FRAME_BYTES);
        return (image == null ? null : MemoryPackSerializer.Deserialize<T>(image)) ?? throw new InvalidDataException("the spool holds no entry where one was kept");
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

    /// <summary>The entries appended.</summary>
    public int Count => m_places.Count;

    #endregion
}
