using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>The blob service of a server that does not say how much a job may store: the engine's interface and nothing else.</summary>
internal class VisionTestBlobServiceSilent : IWitBlobService
{
    #region IWitBlobService

    /// <inheritdoc />
    public Task<string> GetLocalPathAsync(Guid blobId)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public Task<Guid> UploadFileAsync(string localFilePath)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public Task<Guid> UploadBytesAsync(byte[] data, string fileName)
    {
        throw new NotSupportedException();
    }

    #endregion
}
