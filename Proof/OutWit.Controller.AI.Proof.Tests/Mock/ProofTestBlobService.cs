using System.Collections.Concurrent;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// A blob store of files in a folder of the test's own: an upload copies the file in, a download names the
/// stored file. It counts both, and a test can put something in front of either.
/// </summary>
internal sealed class ProofTestBlobService : IWitBlobService
{
    #region Fields

    private readonly ConcurrentDictionary<Guid, string> m_paths = new();
    private readonly ConcurrentDictionary<Guid, string> m_names = new();
    private readonly ConcurrentDictionary<Guid, bool> m_asked = new();
    private readonly string m_folder;
    private int m_downloads;

    #endregion

    #region Constructors

    /// <summary>Makes the store in a folder.</summary>
    /// <param name="folder">The folder; made when missing.</param>
    public ProofTestBlobService(string folder)
    {
        m_folder = folder;
        Directory.CreateDirectory(folder);
    }

    #endregion

    #region Functions

    /// <summary>Replaces the bytes of a stored blob: a blob that is not what its record names.</summary>
    /// <param name="blobId">The blob.</param>
    /// <param name="bytes">Its new bytes.</param>
    public void Overwrite(Guid blobId, byte[] bytes)
    {
        File.WriteAllBytes(m_paths[blobId], bytes);
    }

    /// <summary>Whether the store holds a blob.</summary>
    /// <param name="blobId">The blob.</param>
    /// <returns>True when it does.</returns>
    public bool Holds(Guid blobId)
    {
        return m_paths.ContainsKey(blobId);
    }

    /// <summary>Takes a blob another store holds, under the id it has there.</summary>
    /// <param name="blobId">The blob.</param>
    /// <param name="from">The other store.</param>
    public void Take(Guid blobId, ProofTestBlobService from)
    {
        var path = Path.Combine(m_folder, Path.GetFileName(from.PathOf(blobId)));
        File.Copy(from.PathOf(blobId), path, overwrite: true);
        m_names[blobId] = from.NameOf(blobId);
        m_paths[blobId] = path;
    }

    /// <summary>The file of a stored blob.</summary>
    /// <param name="blobId">The blob.</param>
    /// <returns>Its path.</returns>
    public string PathOf(Guid blobId)
    {
        return m_paths[blobId];
    }

    /// <summary>The name a stored blob was uploaded under.</summary>
    /// <param name="blobId">The blob.</param>
    /// <returns>The name.</returns>
    public string NameOf(Guid blobId)
    {
        return m_names[blobId];
    }

    #endregion

    #region IWitBlobService

    /// <inheritdoc />
    public async Task<string> GetLocalPathAsync(Guid blobId)
    {
        Interlocked.Increment(ref m_downloads);
        m_asked[blobId] = true;
        if (BeforeDownload != null)
            await BeforeDownload(blobId);

        return m_paths.TryGetValue(blobId, out var path) ? path : throw new FileNotFoundException($"Could not find '{Path.Combine(m_folder, blobId.ToString("N"))}'.");
    }

    /// <inheritdoc />
    public async Task<Guid> UploadFileAsync(string localFilePath)
    {
        if (BeforeUpload != null)
            await BeforeUpload(localFilePath);

        var blobId = Guid.NewGuid();
        var path = Path.Combine(m_folder, $"{blobId:N}{Path.GetExtension(localFilePath)}");
        File.Copy(localFilePath, path, overwrite: true);
        m_names[blobId] = Path.GetFileName(localFilePath);
        m_paths[blobId] = path;
        return blobId;
    }

    /// <inheritdoc />
    public Task<Guid> UploadBytesAsync(byte[] data, string fileName)
    {
        var blobId = Guid.NewGuid();
        var path = Path.Combine(m_folder, $"{blobId:N}{Path.GetExtension(fileName)}");
        File.WriteAllBytes(path, data);
        m_names[blobId] = fileName;
        m_paths[blobId] = path;
        return Task.FromResult(blobId);
    }

    #endregion

    #region Properties

    /// <summary>Called before a download is given.</summary>
    public Func<Guid, Task>? BeforeDownload { get; set; }

    /// <summary>Called before an upload is taken.</summary>
    public Func<string, Task>? BeforeUpload { get; set; }

    /// <summary>The blobs the store holds.</summary>
    public int Count => m_paths.Count;

    /// <summary>The ids of the blobs the store holds.</summary>
    public IReadOnlyCollection<Guid> Ids => [.. m_paths.Keys];

    /// <summary>The ids of the blobs that were asked for, whether it holds them or not.</summary>
    public IReadOnlyCollection<Guid> Asked => [.. m_asked.Keys];

    /// <summary>How often a blob was asked for.</summary>
    public int Downloads => Volatile.Read(ref m_downloads);

    #endregion
}
