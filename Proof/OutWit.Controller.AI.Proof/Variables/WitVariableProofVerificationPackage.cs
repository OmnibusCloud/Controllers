using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Variables;

/// <summary>
/// A package of the full stage as it goes to a node (the argument of <c>Proof.Compare</c> and <c>Proof.Kernel</c>): small and
/// inline, the exports named by their blobs and digests, never the exports.
/// </summary>
[Variable("ProofVerificationPackage")]
[MemoryPackable]
public sealed partial class WitVariableProofVerificationPackage : WitVariable<ProofVerificationPackageData?>, IWitVariableFactory<WitVariableProofVerificationPackage>
{
    #region Constructors

    /// <summary>Creates the variable under a name, without a value.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    public WitVariableProofVerificationPackage(string name)
        : base(name)
    {
    }

    /// <summary>Creates the variable under a name with a value.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    /// <param name="value">The value.</param>
    [MemoryPackConstructor]
    public WitVariableProofVerificationPackage(string name, ProofVerificationPackageData? value)
        : base(name, value)
    {
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitVariableProofVerificationPackage variable)
            return false;

        return base.Is(modelBase, tolerance)
               && Value.Check(variable.Value);
    }

    /// <summary>Deep copy of the variable.</summary>
    /// <returns>The copy.</returns>
    public override WitVariableProofVerificationPackage Clone()
    {
        return new WitVariableProofVerificationPackage(Name, GetValue()?.Clone());
    }

    #endregion

    #region IWitVariableFactory

    /// <summary>Creates a variable of this type under a name.</summary>
    /// <param name="name">The variable name in the script's pool.</param>
    /// <returns>The new variable.</returns>
    public static WitVariableProofVerificationPackage Create(string name)
    {
        return new WitVariableProofVerificationPackage(name);
    }

    #endregion
}
