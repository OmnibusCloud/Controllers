using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// The versions a certificate names: the export's Lean, the Mathlib revision, the challenge's profile,
/// the pinned toolchain the verifications ran, and the controller's and model's versions.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateVersionsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateVersionsData other)
            return false;

        return Lean.Is(other.Lean)
               && Mathlib.Is(other.Mathlib)
               && Profile.Check(other.Profile)
               && Toolchain.Check(other.Toolchain)
               && Controller.Is(other.Controller)
               && Model.Is(other.Model);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateVersionsData Clone()
    {
        return new ProofCertificateVersionsData
        {
            Lean = Lean,
            Mathlib = Mathlib,
            Profile = Profile?.Clone(),
            Toolchain = Toolchain.Clone(),
            Controller = Controller,
            Model = Model
        };
    }

    #endregion

    #region Properties

    /// <summary><c>lean</c>: the Lean version and git hash the export declares.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Lean { get; set; } = "";

    /// <summary><c>mathlib</c>: the revision.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Mathlib { get; set; } = "";

    /// <summary><c>profile</c>; null when the profile did not settle.</summary>
    [MemoryPackOrder(2)]
    public ProofCertificateProfileData? Profile { get; set; }

    /// <summary><c>toolchain</c>.</summary>
    [MemoryPackOrder(3)]
    public ProofCertificateToolchainData Toolchain { get; set; } = new();

    /// <summary><c>controller</c>.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Controller { get; set; } = "";

    /// <summary><c>model</c>.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Model { get; set; } = "";

    #endregion
}
