using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>The compiled files of a certificate: the archive's digest and size, and how many modules it holds.</summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateCompiledData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateCompiledData other)
            return false;

        return BlobSha256.Is(other.BlobSha256)
               && BlobBytes.Is(other.BlobBytes)
               && Modules.Is(other.Modules);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateCompiledData Clone()
    {
        return new ProofCertificateCompiledData
        {
            BlobSha256 = BlobSha256,
            BlobBytes = BlobBytes,
            Modules = Modules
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

    /// <summary><c>modules</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int Modules { get; set; }

    #endregion
}
