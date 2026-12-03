using System.IO.Compression;
using MemoryPack;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// Reads the frames of a package blob, held to what its reference names: their kind, their number, the
/// indices they answer for.
/// </summary>
internal static class ProofPackageReader
{
    #region Functions

    /// <summary>
    /// Reads every frame of a package.
    /// </summary>
    /// <typeparam name="T">What a frame is.</typeparam>
    /// <param name="path">The blob's file.</param>
    /// <param name="kind">What its frames must be.</param>
    /// <param name="count">How many it must hold.</param>
    /// <param name="maxFrameBytes">The most bytes of a frame.</param>
    /// <returns>The frames, in the blob's order.</returns>
    /// <exception cref="ProofPackageException">The blob cannot be read as a package of the kind (<see cref="ProofResultWords.PACKAGE_UNREADABLE"/>), or holds another number of frames (<see cref="ProofResultWords.PACKAGE_MISMATCH"/>).</exception>
    /// <exception cref="IOException">The file cannot be opened: a fault of the machine's own.</exception>
    public static List<T> Read<T>(string path, ProofPackageKind kind, int count, int maxFrameBytes) where T : class
    {
        var frames = new List<T>();
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            ProofPackageCodec.ReadHeader(file, kind);
            using var stream = new BrotliStream(file, CompressionMode.Decompress);
            while (ProofPackageCodec.ReadFrame(stream, maxFrameBytes) is { } image)
            {
                if (frames.Count == count)
                    throw new ProofPackageException(ProofResultWords.PACKAGE_MISMATCH, "the package's blob holds more entries than its reference names");

                frames.Add(Decode<T>(image));
            }
        }
        catch (InvalidDataException exception)
        {
            throw new ProofPackageException(ProofResultWords.PACKAGE_UNREADABLE, exception.Message);
        }

        if (frames.Count != count)
            throw new ProofPackageException(ProofResultWords.PACKAGE_MISMATCH, "the package's blob holds fewer entries than its reference names");

        return frames;
    }

    /// <summary>
    /// Holds the indices of a package's entries to its reference: each once, and together those whose digest it names.
    /// </summary>
    /// <param name="indices">The indices.</param>
    /// <param name="digest">The digest the reference names.</param>
    /// <exception cref="ProofPackageException">They are others (<see cref="ProofResultWords.PACKAGE_MISMATCH"/>).</exception>
    public static void EnsureIndices(IReadOnlyCollection<int> indices, string digest)
    {
        if (indices.Any(index => index < 0) || indices.Distinct().Count() != indices.Count || !string.Equals(ProofTickets.IndexDigest(indices), digest, StringComparison.Ordinal))
            throw new ProofPackageException(ProofResultWords.PACKAGE_MISMATCH, "the package's blob does not hold the entries its reference names");
    }

    #endregion

    #region Tools

    private static T Decode<T>(byte[] image) where T : class
    {
        try
        {
            return MemoryPackSerializer.Deserialize<T>(image) ?? throw new InvalidDataException("a frame of the package is empty");
        }
        catch (Exception exception) when (exception is not (InvalidDataException or OutOfMemoryException))
        {
            // Beside its own exception the serializer throws what the bytes led it into: a list of a length below nothing, a date of no day.
            throw new InvalidDataException("a frame of the package is not of its kind");
        }
    }

    #endregion
}
