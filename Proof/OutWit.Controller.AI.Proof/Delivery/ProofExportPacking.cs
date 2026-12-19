using OutWit.Controller.AI.Proof.Model;
using ZstdSharp;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// An export between a file and the blob it travels as: one zstd frame. An export is text that repeats
/// itself, tens to hundreds of megabytes of it, and shrinks several times.
/// </summary>
internal static class ProofExportPacking
{
    #region Constants

    /// <summary>The level: past it an export shrinks by a few percent more and takes several times as long.</summary>
    public const int LEVEL = 5;

    /// <summary>The most bytes of an export a node takes: what its maker may write of one declaration.</summary>
    public const long MAX_EXPORT_BYTES = Lean.ProofLeanExportRequest.DEFAULT_CAP;

    private const int BUFFER = 1 << 20;

    #endregion

    #region Functions

    /// <summary>
    /// Packs an export.
    /// </summary>
    /// <param name="source">The export's file.</param>
    /// <param name="target">The file it is packed into, made anew.</param>
    /// <param name="token">Cancels the packing.</param>
    /// <returns>The size and the SHA-256 of the packed file.</returns>
    /// <exception cref="IOException">A file could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The packing was cancelled.</exception>
    public static (long Bytes, string Sha256) Pack(string source, string target, CancellationToken token)
    {
        using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER))
        using (var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, BUFFER))
        using (var packing = new CompressionStream(output, LEVEL, leaveOpen: true))
            Copy(input, packing, long.MaxValue, token);

        return (new FileInfo(target).Length, ProofPackageCodec.HashFile(target));
    }

    /// <summary>
    /// Unpacks an export, held to the size its record states while it is written.
    /// </summary>
    /// <param name="source">The packed file.</param>
    /// <param name="target">The file it is unpacked into, made anew.</param>
    /// <param name="bytes">The size of the export.</param>
    /// <param name="token">Cancels the unpacking.</param>
    /// <exception cref="ProofPackageException">The file is no zstd frame (<see cref="ProofResultWords.PACKAGE_UNREADABLE"/>), or the export is of another size (<see cref="ProofRunRefusals.EXPORT_SIZE_MISMATCH"/>).</exception>
    /// <exception cref="IOException">The export could not be written.</exception>
    /// <exception cref="OperationCanceledException">The unpacking was cancelled.</exception>
    public static void Unpack(string source, string target, long bytes, CancellationToken token)
    {
        using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.Read, BUFFER);
        long written;
        try
        {
            using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER);
            using var unpacking = new DecompressionStream(input);
            written = Copy(unpacking, output, bytes + 1, token);
        }
        catch (Exception exception) when (exception is ZstdException or EndOfStreamException or InvalidDataException)
        {
            throw new ProofPackageException(ProofResultWords.PACKAGE_UNREADABLE, "a blob of an export cannot be unpacked");
        }

        if (written != bytes)
            throw new ProofPackageException(ProofRunRefusals.EXPORT_SIZE_MISMATCH, "an export is not of the size its record states");
    }

    #endregion

    #region Tools

    /// <summary>Copies a stream up to a bound; what is past it is not read.</summary>
    private static long Copy(Stream input, Stream output, long most, CancellationToken token)
    {
        var buffer = new byte[BUFFER];
        long copied = 0;
        int read;
        while (copied < most && (read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, most - copied))) > 0)
        {
            token.ThrowIfCancellationRequested();
            output.Write(buffer, 0, read);
            copied += read;
        }

        return copied;
    }

    #endregion
}
