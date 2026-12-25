namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>The blob service of a server that cannot answer how much a job may store.</summary>
internal sealed class VisionTestBlobServiceFailing : VisionTestBlobServiceSilent
{
    #region Functions

    /// <summary>The question a server answers with a number.</summary>
    /// <returns>Never.</returns>
    public Task<long> GetJobStorageHeadroomBytesAsync()
    {
        throw new IOException("the disk does not answer");
    }

    #endregion
}
