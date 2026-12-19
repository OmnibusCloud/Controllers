using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Manifest;

/// <summary>
/// The export form's blob and the export it holds: the blob as uploaded, its compression, the export's
/// identity after decompression, and the command that made it (printed for readers).
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofReplayManifestExportData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofReplayManifestExportData other)
            return false;

        return BlobSha256.Is(other.BlobSha256)
               && BlobBytes.Is(other.BlobBytes)
               && Compression.Is(other.Compression)
               && Sha256.Is(other.Sha256)
               && Bytes.Is(other.Bytes)
               && Command.Is(other.Command);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofReplayManifestExportData Clone()
    {
        return new ProofReplayManifestExportData
        {
            BlobSha256 = BlobSha256,
            BlobBytes = BlobBytes,
            Compression = Compression,
            Sha256 = Sha256,
            Bytes = Bytes,
            Command = Command
        };
    }

    #endregion

    #region Properties

    /// <summary><c>blob_sha256</c>: the blob as uploaded.</summary>
    [MemoryPackOrder(0)]
    public string BlobSha256 { get; set; } = "";

    /// <summary><c>blob_bytes</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public long BlobBytes { get; set; }

    /// <summary><c>compression</c>: <c>zstd</c> or <c>none</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Compression { get; set; } = "";

    /// <summary><c>sha256</c>: the NDJSON after decompression.</summary>
    [MemoryPackOrder(3)]
    public string Sha256 { get; set; } = "";

    /// <summary><c>bytes</c>: the NDJSON's length after decompression.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public long Bytes { get; set; }

    /// <summary><c>command</c>: the command that made the export, printed for readers.</summary>
    [MemoryPackOrder(5)]
    public string Command { get; set; } = "";

    #endregion
}
