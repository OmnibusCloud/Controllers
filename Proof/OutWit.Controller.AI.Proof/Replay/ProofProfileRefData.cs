using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// A profile's document as it travels: a blob of the controller's own form of it (<c>proof-profile/1</c> as
/// MemoryPack), named by the blob, its size and its SHA-256, with the profile's id and its identity. A node takes the
/// profile it describes, or finds it held.
/// </summary>
[MemoryPackable]
// Both ends of a package run the same version of the controller (the package names it), so the
// layout is fenced by that version; the explicit orders keep it apart from the order of the text.
public sealed partial class ProofProfileRefData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofProfileRefData other)
            return false;

        return Id.Is(other.Id)
               && ManifestSha256.Is(other.ManifestSha256)
               && BlobId.Is(other.BlobId)
               && Sha256.Is(other.Sha256)
               && Bytes.Is(other.Bytes);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofProfileRefData Clone()
    {
        return new ProofProfileRefData
        {
            Id = Id,
            ManifestSha256 = ManifestSha256,
            BlobId = BlobId,
            Sha256 = Sha256,
            Bytes = Bytes
        };
    }

    #endregion

    #region Properties

    /// <summary>The profile's id: a label for people.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Id { get; set; } = "";

    /// <summary>The SHA-256 of the profile's environment manifest: its identity.</summary>
    [MemoryPackOrder(1)]
    public string ManifestSha256 { get; set; } = "";

    /// <summary>The blob with the document.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public Guid BlobId { get; set; }

    /// <summary>SHA-256 of the blob's bytes, lower-case hex.</summary>
    [MemoryPackOrder(3)]
    public string Sha256 { get; set; } = "";

    /// <summary>Size of the blob in bytes.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public long Bytes { get; set; }

    #endregion
}
