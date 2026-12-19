using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Certificate;

/// <summary>
/// The certificate's five dimensions: statement integrity, axiom integrity, kernel verification,
/// execution integrity and source provenance.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class ProofCertificateDimensionsData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofCertificateDimensionsData other)
            return false;

        return StatementIntegrity.Check(other.StatementIntegrity)
               && AxiomIntegrity.Check(other.AxiomIntegrity)
               && KernelVerification.Check(other.KernelVerification)
               && ExecutionIntegrity.Check(other.ExecutionIntegrity)
               && SourceProvenance.Check(other.SourceProvenance);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofCertificateDimensionsData Clone()
    {
        return new ProofCertificateDimensionsData
        {
            StatementIntegrity = StatementIntegrity.Clone(),
            AxiomIntegrity = AxiomIntegrity.Clone(),
            KernelVerification = KernelVerification.Clone(),
            ExecutionIntegrity = ExecutionIntegrity.Clone(),
            SourceProvenance = SourceProvenance.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary><c>statement_integrity</c>.</summary>
    [MemoryPackOrder(0)]
    public ProofCertificateStatementData StatementIntegrity { get; set; } = new();

    /// <summary><c>axiom_integrity</c>.</summary>
    [MemoryPackOrder(1)]
    public ProofCertificateAxiomsData AxiomIntegrity { get; set; } = new();

    /// <summary><c>kernel_verification</c>.</summary>
    [MemoryPackOrder(2)]
    public ProofCertificateKernelsData KernelVerification { get; set; } = new();

    /// <summary><c>execution_integrity</c>.</summary>
    [MemoryPackOrder(3)]
    public ProofCertificateExecutionData ExecutionIntegrity { get; set; } = new();

    /// <summary><c>source_provenance</c>.</summary>
    [MemoryPackOrder(4)]
    public ProofCertificateSourceData SourceProvenance { get; set; } = new();

    #endregion
}
