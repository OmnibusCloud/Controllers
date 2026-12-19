using System.Security.Cryptography;

namespace OutWit.Controller.AI.Proof.Live.Commands;

/// <summary>
/// A file a job is given: described (its name, its size and its SHA-256) and uploaded as a blob.
/// Only the file's name is printed, never its folder.
/// </summary>
internal static class ProofLiveInput
{
    #region Functions

    /// <summary>
    /// Describes a file and uploads it.
    /// </summary>
    /// <param name="session">The server, the output and the rule, in which the blob's id is allowed.</param>
    /// <param name="label">What the file is to the job: <c>items</c>, <c>manifest</c>, <c>challenge</c>, <c>project</c>.</param>
    /// <param name="path">The file.</param>
    /// <param name="ct">Cancels the upload.</param>
    /// <returns>The blob.</returns>
    public static async Task<Guid> UploadAsync(ProofLiveSession session, string label, string path, CancellationToken ct)
    {
        var (bytes, sha256) = await DescribeAsync(path, ct);
        session.Leaks.Allow(Path.GetFileName(path));
        session.Output.WriteLine($"{label,-9}: {Path.GetFileName(path)}, {bytes} byte(s), sha256 {sha256}");

        var blob = await session.Server.UploadAsync(path, new ProofLiveProgress(session.Output, "upload"), ct);
        session.Leaks.Allow(blob);
        session.Output.WriteLine($"{"",-9}  uploaded as blob {blob}");
        return blob;
    }

    /// <summary>
    /// The size and the SHA-256 of a file, read once.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="ct">Cancels the reading.</param>
    /// <returns>The bytes and the SHA-256 in lower-case hex.</returns>
    public static async Task<(long Bytes, string Sha256)> DescribeAsync(string path, CancellationToken ct)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, ct);
        return (stream.Length, Convert.ToHexStringLower(hash));
    }

    #endregion
}
