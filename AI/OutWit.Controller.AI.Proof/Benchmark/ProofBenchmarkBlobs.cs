using System.Collections.Concurrent;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// The host's blobs of a measurement: files of a folder of the measurement's own, since there is no job and no server to
/// send anything to. A package's entries, its rows and its exports are written, packed, stored and read as a node writes
/// and reads them; what a network would add is not measured.
/// </summary>
internal sealed class ProofBenchmarkBlobs : IWitBlobService
{
    #region Fields

    private readonly ConcurrentDictionary<Guid, string> m_files = new();

    private readonly string m_folder;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the store.
    /// </summary>
    /// <param name="folder">Its folder, which is made and is the caller's to remove.</param>
    /// <exception cref="IOException">The folder could not be made.</exception>
    public ProofBenchmarkBlobs(string folder)
    {
        m_folder = folder;
        Directory.CreateDirectory(folder);
    }

    #endregion

    #region IWitBlobService

    /// <inheritdoc />
    public Task<string> GetLocalPathAsync(Guid blobId)
    {
        return m_files.TryGetValue(blobId, out var path) ? Task.FromResult(path) : Task.FromException<string>(new FileNotFoundException("The measurement has no such blob."));
    }

    /// <inheritdoc />
    public Task<Guid> UploadFileAsync(string localFilePath)
    {
        return StoreAsync(path => File.Copy(localFilePath, path));
    }

    /// <inheritdoc />
    public Task<Guid> UploadBytesAsync(byte[] data, string fileName)
    {
        return StoreAsync(path => File.WriteAllBytes(path, data));
    }

    #endregion

    #region Tools

    private Task<Guid> StoreAsync(Action<string> write)
    {
        var blobId = Guid.NewGuid();
        var path = Path.Combine(m_folder, $"{blobId:N}.bin");
        write(path);
        m_files[blobId] = path;
        return Task.FromResult(blobId);
    }

    #endregion
}
