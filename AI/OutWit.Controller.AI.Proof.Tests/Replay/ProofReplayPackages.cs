using System.Security.Cryptography;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// Packages of the full stage as a host makes them, for the tests without Lean: the small sample export
/// (three theorems) packed or plain, a challenge's export, the standard policy, the caps of the rule.
/// </summary>
internal static class ProofReplayPackages
{
    #region Constants

    /// <summary>The theorems the sample export declares.</summary>
    public static readonly IReadOnlyList<string> THEOREMS = ProofExportSample.THEOREMS;

    #endregion

    #region Functions

    /// <summary>The sample export's bytes.</summary>
    /// <returns>The bytes.</returns>
    public static byte[] Export()
    {
        return ProofExportSample.Base().Export.ToBytes();
    }

    /// <summary>A challenge's export: other bytes than the solution's.</summary>
    /// <returns>The bytes.</returns>
    public static byte[] Challenge()
    {
        var bytes = Export();
        return [.. bytes.Take(bytes.Length / 2)];
    }

    /// <summary>Packs bytes into one zstd frame, as an export travels.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The frame.</returns>
    public static byte[] Pack(byte[] bytes)
    {
        using var compressor = new ZstdSharp.Compressor(ProofExportPacking.LEVEL);
        return compressor.Wrap(bytes).ToArray();
    }

    /// <summary>A package for an export and a challenge's export, as the host states them.</summary>
    /// <param name="verification"><c>compare</c> or <c>kernel</c>.</param>
    /// <param name="export">The export, decompressed.</param>
    /// <param name="blob">The export's blob: packed, or the export itself.</param>
    /// <param name="exportBlobId">The export's blob.</param>
    /// <param name="challenge">The challenge's export, decompressed.</param>
    /// <param name="challengeBlobId">The challenge's export's blob.</param>
    /// <returns>The package.</returns>
    public static ProofVerificationPackageData Package(string verification, byte[] export, byte[] blob, Guid exportBlobId, byte[] challenge, Guid challengeBlobId)
    {
        var packed = !blob.AsSpan().SequenceEqual(export);
        return new ProofVerificationPackageData
        {
            Verification = verification,
            Ticket = ProofTickets.New(),
            RequiredControllerVersion = ControllerBuildInfo.VERSION,
            ExportBlobId = exportBlobId,
            ExportBlobSha256 = Sha256(blob),
            ExportBlobBytes = blob.Length,
            ExportCompression = packed ? ProofRunWords.ZSTD : ProofRunWords.NONE,
            ExportSha256 = Sha256(export),
            ExportBytes = export.Length,
            ChallengeExportBlobId = challengeBlobId,
            ChallengeExportSha256 = Sha256(challenge),
            ChallengeExportBytes = challenge.Length,
            Lean = ProofExportBuilder.LEAN,
            LeanGithash = ProofExportBuilder.GITHASH,
            Theorems = [.. THEOREMS],
            Caps = ProofReplayCaps.Of(verification, export.Length, challenge.Length),
            PermittedAxioms = [.. ProofAxioms.STANDARD]
        };
    }

    /// <summary>A package of the sample export, packed, with blobs that are not fetched.</summary>
    /// <param name="verification"><c>compare</c> or <c>kernel</c>.</param>
    /// <returns>The package.</returns>
    public static ProofVerificationPackageData Sample(string verification = ProofResultWords.COMPARE)
    {
        var export = Export();
        return Package(verification, export, Pack(export), Guid.NewGuid(), Challenge(), Guid.NewGuid());
    }

    /// <summary>The SHA-256 of bytes, as the documents write it.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>64 lower-case hexadecimal digits.</returns>
    public static string Sha256(byte[] bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    #endregion
}
