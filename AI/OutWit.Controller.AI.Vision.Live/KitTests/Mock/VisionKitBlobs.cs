using System.Collections.Concurrent;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Live.KitTests.Mock;

/// <summary>
/// The blob store the kit's host and nodes share: a folder of files, a blob a file named by its id.
/// </summary>
internal sealed class VisionKitBlobs : IWitBlobService
{
    #region Fields

    private readonly ConcurrentDictionary<Guid, string> m_paths = new();

    private readonly string m_folder;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the store.
    /// </summary>
    /// <param name="folder">Its folder; made when it is not there.</param>
    public VisionKitBlobs(string folder)
    {
        m_folder = folder;
        Directory.CreateDirectory(m_folder);
    }

    #endregion

    #region Functions

    /// <summary>
    /// The bytes of a blob.
    /// </summary>
    /// <param name="blobId">The blob.</param>
    /// <returns>Its bytes.</returns>
    public byte[] Read(Guid blobId)
    {
        return File.ReadAllBytes(m_paths[blobId]);
    }

    /// <summary>
    /// Copies a blob to a file.
    /// </summary>
    /// <param name="blobId">The blob.</param>
    /// <param name="path">The file.</param>
    public void CopyTo(Guid blobId, string path)
    {
        File.Copy(m_paths[blobId], path, overwrite: true);
    }

    #endregion

    #region IWitBlobService

    /// <inheritdoc />
    public Task<string> GetLocalPathAsync(Guid blobId)
    {
        if (!m_paths.TryGetValue(blobId, out var path))
            throw new FileNotFoundException("The blob is not in the kit's blob store.");

        return Task.FromResult(path);
    }

    /// <inheritdoc />
    public Task<Guid> UploadFileAsync(string localFilePath)
    {
        var blobId = Guid.NewGuid();
        var destination = Path.Combine(m_folder, $"{blobId:N}{Path.GetExtension(localFilePath)}");
        File.Copy(localFilePath, destination, overwrite: true);
        m_paths[blobId] = destination;
        return Task.FromResult(blobId);
    }

    /// <inheritdoc />
    public Task<Guid> UploadBytesAsync(byte[] data, string fileName)
    {
        var blobId = Guid.NewGuid();
        var destination = Path.Combine(m_folder, $"{blobId:N}{Path.GetExtension(fileName)}");
        File.WriteAllBytes(destination, data);
        m_paths[blobId] = destination;
        return Task.FromResult(blobId);
    }

    #endregion

    #region Properties

    /// <summary>The store's folder.</summary>
    public string Folder => m_folder;

    #endregion
}
