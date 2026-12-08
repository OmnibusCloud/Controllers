using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// The challenge's trusted environment as a certificate names it: its id, its manifest's digest, how
/// many machines agreed on it, and whether it was reproduced from source.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateProfileData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateProfileData other)
            return false;

        return Id.Is(other.Id)
               && ManifestSha256.Is(other.ManifestSha256)
               && MachinesAgreed.Is(other.MachinesAgreed)
               && ReproducedFromSource.Is(other.ReproducedFromSource);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateProfileData Clone()
    {
        return new ProofCertificateProfileData
        {
            Id = Id,
            ManifestSha256 = ManifestSha256,
            MachinesAgreed = MachinesAgreed,
            ReproducedFromSource = ReproducedFromSource
        };
    }

    #endregion

    #region Properties

    /// <summary><c>id</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Id { get; set; } = "";

    /// <summary><c>manifest_sha256</c>.</summary>
    [MemoryPackOrder(1)]
    public string ManifestSha256 { get; set; } = "";

    /// <summary><c>machines_agreed</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int MachinesAgreed { get; set; }

    /// <summary><c>reproduced_from_source</c>: as the profile document says it (<see cref="ProofProfileData.ReproducedFromSource"/>).</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public bool ReproducedFromSource { get; set; }

    #endregion
}
