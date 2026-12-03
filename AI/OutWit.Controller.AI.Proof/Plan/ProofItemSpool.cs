using MemoryPack;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// A file the host keeps the taken items of a set in while it reads the set: each is appended as the reader
/// takes it, and read back by its place once the set is read and the run knows how many it has, which
/// decides the packages. The items of a set are never together in memory: what is, is where each begins.
/// </summary>
internal sealed class ProofItemSpool : IDisposable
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
    public ProofItemSpool(string folder)
    {
        m_path = Path.Combine(folder, $"{Guid.NewGuid():N}.spool");
        m_file = new FileStream(m_path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
    }

    #endregion

    #region Functions

    /// <summary>Appends an item.</summary>
    /// <param name="item">The item as it travels.</param>
    /// <exception cref="IOException">The file could not be written.</exception>
    public void Append(ProofItemData item)
    {
        var image = MemoryPackSerializer.Serialize(item);
        m_places.Add(m_end);
        if (m_file.Position != m_end)
            m_file.Position = m_end;

        ProofPackageCodec.WriteFrame(m_file, image);
        m_end += ProofPackageCodec.FRAME_HEAD_LENGTH + image.Length;
    }

    /// <summary>Reads an item back.</summary>
    /// <param name="place">Its place among those appended, from 0.</param>
    /// <returns>The item.</returns>
    /// <exception cref="InvalidDataException">The file is not what was written.</exception>
    public ProofItemData Read(int place)
    {
        m_file.Position = m_places[place];
        var image = ProofPackageCodec.ReadFrame(m_file, ProofPackageCodec.MAX_ENTRY_FRAME_BYTES);
        return (image == null ? null : MemoryPackSerializer.Deserialize<ProofItemData>(image)) ?? throw new InvalidDataException("the spool holds no item where one was kept");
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

    /// <summary>The items appended.</summary>
    public int Count => m_places.Count;

    #endregion
}
