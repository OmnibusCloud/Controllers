using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Settlement;

/// <summary>
/// A blob read from the file the host's blob service gives. The file is the server's temporary copy, and it lives only
/// for hours: a run whose rounds take longer finds a path of its first activity gone in a later one, or loses it
/// between the question and the reading. So the path is asked for at every reading and never kept, and a copy that
/// went away in between is asked for once more.
/// </summary>
internal static class VisionBlobFile
{
    #region Functions

    /// <summary>Reads a blob.</summary>
    /// <typeparam name="T">What the reading gives.</typeparam>
    /// <param name="blobs">The host's blob service.</param>
    /// <param name="blobId">The blob.</param>
    /// <param name="read">Reads the file at a path, whole, before it returns.</param>
    /// <returns>What the reading gave.</returns>
    /// <exception cref="IOException">The blob has no file, twice.</exception>
    public static async Task<T> ReadAsync<T>(IWitBlobService blobs, Guid blobId, Func<string, T> read)
    {
        try
        {
            return read(await blobs.GetLocalPathAsync(blobId));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return read(await blobs.GetLocalPathAsync(blobId));
        }
    }

    #endregion
}
