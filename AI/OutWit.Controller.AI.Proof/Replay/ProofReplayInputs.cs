using System.Buffers.Binary;
using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using ZstdSharp;
using ZstdSharp.Unsafe;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// A verification's inputs on the node, held to its package before any program reads them:
/// <list type="number">
/// <item>the export's blob is the size and the SHA-256 the package names, else the node does not
/// work on the package (<c>package_hash_mismatch</c>): the host checked the blob against the
/// manifest, so another one is what the transfer gave;</item>
/// <item>the structural pre-check reads the blob in one pass (decompressing a zstd blob as it reads)
/// with the SHA-256 and the length of the export computed on the way: its refusal ends the copy with
/// its code, and nothing is written;</item>
/// <item>an export the pre-check accepted must be the length and the SHA-256 the package names, else
/// the copy ends with <c>export_size_mismatch</c> or <c>export_digest_mismatch</c>, which the copies
/// agree on as on a pre-check's code;</item>
/// <item>only then is the export written into the job's folder, decompressed with its SHA-256 on the
/// way and held to the one the pre-check read;</item>
/// <item>the challenge's export (<c>compare</c>) is the length and the SHA-256 the package names
/// once unpacked, else the node does not work on the package.</item>
/// </list>
/// A zstd frame may ask for a window of 128 MiB at the most, here as in the pre-check.
/// </summary>
internal static class ProofReplayInputs
{
    #region Constants

    /// <summary>The export as the programs read it, in the job's folder.</summary>
    public const string SOLUTION = "solution.ndjson";

    /// <summary>The challenge's export as the comparator reads it, in the job's folder.</summary>
    public const string CHALLENGE = "challenge.ndjson";

    /// <summary>The first four bytes of a zstd frame, as a number read low byte first.</summary>
    public const uint ZSTD_MAGIC = 0xFD2FB528;

    private const int BUFFER = 1 << 20;

    #endregion

    #region Functions

    /// <summary>
    /// The pre-check of an export from its blob, the blob held to the package first.
    /// </summary>
    /// <param name="blob">The blob's file.</param>
    /// <param name="package">The package.</param>
    /// <param name="progress">Told the blob's bytes read so far; null: nobody is told.</param>
    /// <param name="token">Cancels the reading.</param>
    /// <returns>The pre-check's verdict, with the blob's digest and size; and the refusal of the export's identity, empty when it is the package's.</returns>
    /// <exception cref="ProofPackageException">The blob is not the package's, or cannot be read.</exception>
    /// <exception cref="OperationCanceledException">The reading was cancelled.</exception>
    public static (ProofExportCheckData Precheck, string Refusal) Check(string blob, ProofVerificationPackageData package, Action<long>? progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(blob);
        ArgumentNullException.ThrowIfNull(package);

        ProofPackageRules.EnsureFile(blob, package.ExportBlobBytes, package.ExportBlobSha256, "the export's blob");
        var zstd = package.ExportCompression == ProofRunWords.ZSTD;
        var expectations = new ProofExportExpectations
        {
            Lean = package.Lean,
            LeanGithash = package.LeanGithash,
            Theorems = package.Theorems,
            Bytes = package.ExportBytes,
            BlobBytes = zstd ? package.ExportBlobBytes : 0
        };

        ProofExportCheckData precheck;
        try
        {
            using var stream = new FileStream(blob, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER);
            precheck = zstd
                ? ProofExportZstd.Check(stream, expectations, progress: progress, cancellation: token)
                : ProofExportPrecheck.Check(stream, expectations, progress: progress, cancellation: token);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ProofPackageException(ProofResultWords.PACKAGE_UNREADABLE, "the export's blob cannot be read");
        }

        if (!precheck.IsAccepted)
            return (precheck, "");

        if (precheck.Bytes != package.ExportBytes)
            return (precheck, ProofRunRefusals.EXPORT_SIZE_MISMATCH);

        return (precheck, string.Equals(precheck.Sha256, package.ExportSha256, StringComparison.Ordinal) ? "" : ProofRunRefusals.EXPORT_DIGEST_MISMATCH);
    }

    /// <summary>
    /// Writes the export the pre-check accepted into the job's folder, held to the SHA-256 it read.
    /// </summary>
    /// <param name="blob">The blob's file.</param>
    /// <param name="package">The package.</param>
    /// <param name="folder">The job's folder.</param>
    /// <param name="progress">Told the export's bytes written so far; null: nobody is told.</param>
    /// <param name="token">Cancels the writing.</param>
    /// <returns>The export's file.</returns>
    /// <exception cref="ProofPackageException">The blob gave other bytes than it did to the pre-check, or cannot be read.</exception>
    /// <exception cref="IOException">The export could not be written.</exception>
    /// <exception cref="OperationCanceledException">The writing was cancelled.</exception>
    public static string Export(string blob, ProofVerificationPackageData package, string folder, Action<long>? progress, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(package);

        var path = Path.Combine(folder, SOLUTION);
        var (bytes, sha256) = Unpack(blob, path, package.ExportCompression == ProofRunWords.ZSTD, package.ExportBytes, progress, token);
        if (bytes != package.ExportBytes || !string.Equals(sha256, package.ExportSha256, StringComparison.Ordinal))
            throw new ProofPackageException(ProofResultWords.PACKAGE_HASH_MISMATCH, "the export's blob gave other bytes than the pre-check read");

        return path;
    }

    /// <summary>
    /// Writes the challenge's export into the job's folder, held to the length and the SHA-256 the package names.
    /// </summary>
    /// <param name="blob">The blob's file: the export, or one zstd frame of it.</param>
    /// <param name="package">The package.</param>
    /// <param name="folder">The job's folder.</param>
    /// <param name="token">Cancels the writing.</param>
    /// <returns>The challenge's export's file, and its SHA-256 as read.</returns>
    /// <exception cref="ProofPackageException">It is not the package's, or cannot be read.</exception>
    /// <exception cref="IOException">It could not be written.</exception>
    /// <exception cref="OperationCanceledException">The writing was cancelled.</exception>
    public static (string Path, string Sha256) Challenge(string blob, ProofVerificationPackageData package, string folder, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(package);

        var path = Path.Combine(folder, CHALLENGE);
        var (bytes, sha256) = Unpack(blob, path, IsZstd(blob), package.ChallengeExportBytes, null, token);
        if (bytes != package.ChallengeExportBytes || !string.Equals(sha256, package.ChallengeExportSha256, StringComparison.Ordinal))
            throw new ProofPackageException(ProofResultWords.PACKAGE_HASH_MISMATCH, "the challenge's export is not of the size and the SHA-256 the package names");

        return (path, sha256);
    }

    /// <summary>Whether a file starts with the magic number of a zstd frame.</summary>
    /// <param name="path">The file.</param>
    /// <returns>True when it does.</returns>
    /// <exception cref="ProofPackageException">It cannot be read.</exception>
    public static bool IsZstd(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            Span<byte> head = stackalloc byte[4];
            return stream.ReadAtLeast(head, 4, throwOnEndOfStream: false) == 4 && BinaryPrimitives.ReadUInt32LittleEndian(head) == ZSTD_MAGIC;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ProofPackageException(ProofResultWords.PACKAGE_UNREADABLE, "a blob of the package cannot be read");
        }
    }

    #endregion

    #region Tools

    /// <summary>
    /// Writes a blob's export into a file, decompressing a zstd blob, with its SHA-256 on the way. No
    /// more than one byte past the stated length is written: what is longer is another export.
    /// </summary>
    private static (long Bytes, string Sha256) Unpack(string blob, string path, bool zstd, long bytes, Action<long>? progress, CancellationToken token)
    {
        try
        {
            using var input = new FileStream(blob, FileMode.Open, FileAccess.Read, FileShare.Read, BUFFER);
            using var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, BUFFER);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            Stream source = input;
            DecompressionStream? decoder = null;
            if (zstd)
            {
                decoder = new DecompressionStream(input, checkEndOfStream: true, leaveOpen: true);
                decoder.SetParameter(ZSTD_dParameter.ZSTD_d_windowLogMax, ProofExportLimits.ZSTD_WINDOW_LOG);
                source = decoder;
            }

            using (decoder)
            {
                var buffer = new byte[BUFFER];
                long written = 0;
                int read;
                while (written <= bytes && (read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, bytes + 1 - written))) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, read);
                    hash.AppendData(buffer, 0, read);
                    written += read;
                    progress?.Invoke(written);
                }

                return (written, Convert.ToHexStringLower(hash.GetHashAndReset()));
            }
        }
        catch (Exception exception) when (exception is ZstdException or EndOfStreamException or InvalidDataException)
        {
            throw new ProofPackageException(ProofResultWords.PACKAGE_UNREADABLE, "a blob of the package cannot be unpacked");
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException)
        {
            throw new ProofPackageException(ProofResultWords.PACKAGE_UNREADABLE, "a blob of the package cannot be read");
        }
    }

    #endregion
}
