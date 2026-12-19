using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>The certificate's two stages, each <c>run</c> or <c>not_run</c>.</summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateStagesData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateStagesData other)
            return false;

        return Fast.Check(other.Fast)
               && Full.Check(other.Full);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateStagesData Clone()
    {
        return new ProofCertificateStagesData
        {
            Fast = Fast.Clone(),
            Full = Full.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary><c>fast</c>: always <c>not_run</c> in the export form.</summary>
    [MemoryPackOrder(0)]
    public ProofCertificateFastData Fast { get; set; } = new();

    /// <summary><c>full</c>: <c>not_run</c> for <c>stages: fast</c>.</summary>
    [MemoryPackOrder(1)]
    public ProofCertificateFullData Full { get; set; } = new();

    #endregion
}
