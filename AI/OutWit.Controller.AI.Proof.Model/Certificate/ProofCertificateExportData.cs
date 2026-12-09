using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// The export a certificate rests on: the blob, the declared identity after decompression, whether the
/// nodes found that identity, the meta line, the pre-check's verdict and counts, and for the compiled
/// form the statement check the machines that made the export ran on it.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateExportData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateExportData other)
            return false;

        return BlobSha256.Is(other.BlobSha256)
               && BlobBytes.Is(other.BlobBytes)
               && Compression.Is(other.Compression)
               && Sha256.Is(other.Sha256)
               && Bytes.Is(other.Bytes)
               && Verified.Is(other.Verified)
               && Meta.Check(other.Meta)
               && Precheck.Check(other.Precheck)
               && StatementCheck.Check(other.StatementCheck);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateExportData Clone()
    {
        return new ProofCertificateExportData
        {
            BlobSha256 = BlobSha256,
            BlobBytes = BlobBytes,
            Compression = Compression,
            Sha256 = Sha256,
            Bytes = Bytes,
            Verified = Verified,
            Meta = Meta?.Clone(),
            Precheck = Precheck?.Clone(),
            StatementCheck = StatementCheck?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary><c>blob_sha256</c>.</summary>
    [MemoryPackOrder(0)]
    public string BlobSha256 { get; set; } = "";

    /// <summary><c>blob_bytes</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public long BlobBytes { get; set; }

    /// <summary><c>compression</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Compression { get; set; } = "";

    /// <summary><c>sha256</c>: the manifest's declared value, always there.</summary>
    [MemoryPackOrder(3)]
    public string Sha256 { get; set; } = "";

    /// <summary><c>bytes</c>: the manifest's declared value, always there.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public long Bytes { get; set; }

    /// <summary>
    /// <c>verified</c>: true when the nodes' length and SHA-256 after decompression matched; never false;
    /// null when they did not compare, or found a mismatch.
    /// </summary>
    [ToString]
    [MemoryPackOrder(5)]
    public bool? Verified { get; set; }

    /// <summary><c>meta</c>: the first line as read.</summary>
    [MemoryPackOrder(6)]
    public ProofExportMetaData? Meta { get; set; }

    /// <summary><c>precheck</c>: the nodes' agreed verdict and counts; null when the pre-check did not settle.</summary>
    [MemoryPackOrder(7)]
    public ProofExportCheckData? Precheck { get; set; }


    /// <summary>
    /// <c>statement_check</c>: the comparator's statement check and axiom audit without its kernels, as the
    /// copies that made the compiled form's export ran it; null in the export form, and when the export or its
    /// pre-check did not complete or was refused.
    /// </summary>
    [MemoryPackOrder(8)]
    public ProofCertificateStatementCheckData? StatementCheck { get; set; }

    #endregion
}
