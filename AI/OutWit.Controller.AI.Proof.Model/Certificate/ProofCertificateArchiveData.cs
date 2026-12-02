using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// One toolchain a reader fetches: the Lean version, the platform, the official archive's URL and its
/// SHA-256.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateArchiveData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateArchiveData other)
            return false;

        return Lean.Is(other.Lean)
               && Platform.Is(other.Platform)
               && Url.Is(other.Url)
               && Sha256.Is(other.Sha256);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateArchiveData Clone()
    {
        return new ProofCertificateArchiveData
        {
            Lean = Lean,
            Platform = Platform,
            Url = Url,
            Sha256 = Sha256
        };
    }

    #endregion

    #region Properties

    /// <summary><c>lean</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Lean { get; set; } = "";

    /// <summary><c>platform</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Platform { get; set; } = "";

    /// <summary><c>url</c>.</summary>
    [MemoryPackOrder(2)]
    public string Url { get; set; } = "";

    /// <summary><c>sha256</c>.</summary>
    [MemoryPackOrder(3)]
    public string Sha256 { get; set; } = "";

    #endregion
}
