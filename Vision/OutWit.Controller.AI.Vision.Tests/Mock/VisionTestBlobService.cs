using System.Collections.Concurrent;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>The blob store the rig's host and its in-process nodes share: a folder of files, each blob under a new id.</summary>
internal sealed class VisionTestBlobService : IWitBlobService
{
    #region Fields

    private readonly ConcurrentDictionary<Guid, string> m_blobPaths = new();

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

    #endregion

    #region IWitBlobService

    /// <inheritdoc />
    public Task<string> GetLocalPathAsync(Guid blobId)
    {
        if (!m_blobPaths.TryGetValue(blobId, out var path))
            throw new FileNotFoundException("The blob is not in the test's blob store.");

        return Task.FromResult(path);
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

    /// <summary>The store's folder.</summary>
    public string Folder => m_storagePath;

    #endregion
}
