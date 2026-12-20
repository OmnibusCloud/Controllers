using System.Collections.Concurrent;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// The blob store the rig's host and its in-process nodes share: a folder of files, each blob under a new id. It says
/// how much one job may store when a test sets it (<see cref="StorageRoom"/>), as a server does, and it can give every
/// path for one reading only (<see cref="Fleeting"/>), as a server whose temporary copies live for hours does in a run
/// that takes longer.
/// </summary>
internal sealed class VisionTestBlobService : IWitBlobService
{
    #region Fields

    private readonly ConcurrentDictionary<Guid, string> m_blobPaths = new();

    private readonly ConcurrentDictionary<Guid, string> m_copies = new();

    private readonly string m_storagePath;

    #endregion

    #region Constructors

    /// <summary>Makes the store.</summary>
    /// <param name="storagePath">Its folder.</param>
    public VisionTestBlobService(string storagePath)
    {
        m_storagePath = storagePath;
        Directory.CreateDirectory(m_storagePath);
    }

    #endregion

    #region Functions

    /// <summary>The bytes of a blob.</summary>
    /// <param name="blobId">The blob.</param>
    /// <returns>Its bytes.</returns>
    public byte[] Read(Guid blobId)
    {
        return File.ReadAllBytes(m_blobPaths[blobId]);
    }

    /// <summary>Deletes every temporary copy given so far: each path anyone holds is gone.</summary>
    public void DeleteCopies()
    {
        foreach (var copy in m_copies.Values)
            File.Delete(copy);
        m_copies.Clear();
    }

    /// <summary>How much one job may store, as a server's blob service says it: the engine's interface has no such member, and the controllers find it by its name.</summary>
    /// <returns>The bytes.</returns>
    public Task<long> GetJobStorageHeadroomBytesAsync()
    {
        return Task.FromResult(StorageRoom);
    }

    #endregion

    #region IWitBlobService

    /// <inheritdoc />
    public Task<string> GetLocalPathAsync(Guid blobId)
    {
        if (!m_blobPaths.TryGetValue(blobId, out var path))
            throw new FileNotFoundException("The blob is not in the test's blob store.");

        if (!Fleeting)
            return Task.FromResult(path);

        // The earlier path of this blob is gone once it is asked for again.
        var copy = Path.Combine(m_storagePath, $"copy-{Guid.NewGuid():N}{Path.GetExtension(path)}");
        File.Copy(path, copy);
        if (m_copies.TryGetValue(blobId, out var earlier))
            File.Delete(earlier);
        m_copies[blobId] = copy;
        return Task.FromResult(copy);
    }

    /// <inheritdoc />
    public Task<Guid> UploadFileAsync(string localFilePath)
    {
        var blobId = Guid.NewGuid();
        var destinationPath = Path.Combine(m_storagePath, $"{blobId:N}{Path.GetExtension(localFilePath)}");
        File.Copy(localFilePath, destinationPath, overwrite: true);
        m_blobPaths[blobId] = destinationPath;
        return Task.FromResult(blobId);
    }

    /// <inheritdoc />
    public Task<Guid> UploadBytesAsync(byte[] data, string fileName)
    {
        var blobId = Guid.NewGuid();
        var destinationPath = Path.Combine(m_storagePath, $"{blobId:N}{Path.GetExtension(fileName)}");
        File.WriteAllBytes(destinationPath, data);
        m_blobPaths[blobId] = destinationPath;
        return Task.FromResult(blobId);
    }

    #endregion

    #region Properties

    /// <summary>The bytes one job may store: 0 for a server that states no number.</summary>
    public long StorageRoom { get; set; }

    /// <summary>Whether every path given is a temporary copy.</summary>
    public bool Fleeting { get; set; }

    /// <summary>The store's folder.</summary>
    public string Folder => m_storagePath;

    #endregion
}
