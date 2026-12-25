using System.Collections.Concurrent;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Corpus.Tests.Mock;

/// <summary>
/// A blob service that writes down every blob it is asked for and every blob it takes: what a
/// node needed and what it made.
/// </summary>
internal sealed class CorpusRecordingBlobService : IWitBlobService
{
    #region Fields

    private readonly IWitBlobService m_inner;

    private readonly ConcurrentQueue<Guid> m_downloaded = new();

    private readonly ConcurrentQueue<Guid> m_uploaded = new();

    #endregion

    #region Constructors

    public CorpusRecordingBlobService(IWitBlobService inner)
    {
        m_inner = inner;
    }

    #endregion

    #region IWitBlobService

    public Task<string> GetLocalPathAsync(Guid blobId)
    {
        m_downloaded.Enqueue(blobId);
        return m_inner.GetLocalPathAsync(blobId);
    }

    public async Task<Guid> UploadFileAsync(string localFilePath)
    {
        var blobId = await m_inner.UploadFileAsync(localFilePath);
        m_uploaded.Enqueue(blobId);
        return blobId;
    }

    public async Task<Guid> UploadBytesAsync(byte[] data, string fileName)
    {
        var blobId = await m_inner.UploadBytesAsync(data, fileName);
        m_uploaded.Enqueue(blobId);
        return blobId;
    }

    #endregion

    #region Properties

    /// <summary>The blobs asked for, in order.</summary>
    public IReadOnlyList<Guid> Downloaded => [.. m_downloaded];

    /// <summary>The blobs taken, in order.</summary>
    public IReadOnlyList<Guid> Uploaded => [.. m_uploaded];

    #endregion
}
