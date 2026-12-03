using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Delivery;

/// <summary>
/// An export as it travels: a blob of its own, compressed, and what its bytes are once they are unpacked.
/// Whoever reads it holds the blob to its digest before it unpacks it, and the export to its own after.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
internal sealed partial class ProofExportBlobData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofExportBlobData other)
            return false;

        return BlobId.Is(other.BlobId)
               && BlobSha256.Is(other.BlobSha256)
               && BlobBytes.Is(other.BlobBytes)
               && Sha256.Is(other.Sha256)
               && Bytes.Is(other.Bytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofExportBlobData Clone()
    {
        return new ProofExportBlobData
        {
            BlobId = BlobId,
            BlobSha256 = BlobSha256,
            BlobBytes = BlobBytes,
            Sha256 = Sha256,
            Bytes = Bytes
        };
    }

    #endregion

    #region Properties

    /// <summary>The blob: one zstd frame of the export.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public Guid BlobId { get; set; }

    /// <summary>SHA-256 of the blob's bytes.</summary>
    [MemoryPackOrder(1)]
    public string BlobSha256 { get; set; } = "";

    /// <summary>Size of the blob, in bytes.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public long BlobBytes { get; set; }

    /// <summary>SHA-256 of the export, unpacked.</summary>
    [MemoryPackOrder(3)]
    public string Sha256 { get; set; } = "";

    /// <summary>Size of the export, unpacked, in bytes.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public long Bytes { get; set; }

    #endregion
}
