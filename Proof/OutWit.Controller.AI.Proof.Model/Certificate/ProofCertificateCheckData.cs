using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// One file a step of a reader's recipe holds to its SHA-256: the file, relative to the step's folder, and the digest
/// the certificate states for it.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateCheckData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateCheckData other)
            return false;

        return Path.Is(other.Path)
               && Sha256.Is(other.Sha256);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateCheckData Clone()
    {
        return new ProofCertificateCheckData
        {
            Path = Path,
            Sha256 = Sha256
        };
    }

    #endregion

    #region Properties

    /// <summary><c>path</c>: the file, relative to the step's folder, with forward slashes.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Path { get; set; } = "";

    /// <summary><c>sha256</c>: the digest the file must have.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Sha256 { get; set; } = "";

    #endregion
}
