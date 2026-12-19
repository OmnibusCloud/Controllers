using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// One kernel of a certificate: its name and version, the verification it ran in, its settled outcome
/// and the bound copies that gave it.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateKernelData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateKernelData other)
            return false;

        return Name.Is(other.Name)
               && Version.Is(other.Version)
               && Verification.Is(other.Verification)
               && Outcome.Is(other.Outcome)
               && MachinesAgreed.Is(other.MachinesAgreed);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateKernelData Clone()
    {
        return new ProofCertificateKernelData
        {
            Name = Name,
            Version = Version,
            Verification = Verification,
            Outcome = Outcome,
            MachinesAgreed = MachinesAgreed
        };
    }

    #endregion

    #region Properties

    /// <summary><c>name</c>.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public string Name { get; set; } = "";

    /// <summary><c>version</c>.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public string Version { get; set; } = "";

    /// <summary><c>verification</c>.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public string Verification { get; set; } = "";

    /// <summary><c>outcome</c>.</summary>
    [ToString]
    [MemoryPackOrder(3)]
    public string Outcome { get; set; } = "";

    /// <summary><c>machines_agreed</c>.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public int MachinesAgreed { get; set; }

    #endregion
}
