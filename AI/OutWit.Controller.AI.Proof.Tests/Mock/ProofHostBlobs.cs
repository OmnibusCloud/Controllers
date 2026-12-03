using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>The host's blobs as a host activity asks for them, when a test runs it without an engine: files it was given, by their ids.</summary>
internal sealed class ProofHostBlobs : IWitBlobService
{
    #region Fields

    private readonly Dictionary<Guid, string> m_paths = [];

    #endregion

    #region Functions

    /// <summary>Puts a file under an id.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The id.</returns>
    public Guid Add(string path)
    {
        var blobId = Guid.NewGuid();
        m_paths.Add(blobId, path);
        return blobId;
    }

    #endregion

    #region IWitBlobService

    /// <inheritdoc />
    public Task<string> GetLocalPathAsync(Guid blobId)
    {
        return Task.FromResult(m_paths[blobId]);
    }

    /// <inheritdoc />
    public Task<Guid> UploadFileAsync(string localFilePath)
    {
        throw new NotSupportedException("this activity stores nothing");
    }

    /// <inheritdoc />
    public Task<Guid> UploadBytesAsync(byte[] data, string fileName)
    {
        throw new NotSupportedException("this activity stores nothing");
    }

    #endregion
}
