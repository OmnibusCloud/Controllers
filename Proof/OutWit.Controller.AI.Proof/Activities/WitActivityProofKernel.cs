using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// One copy of the full stage's second verification of a <c>replay</c>: the second kernel of the
/// toolchain, nanoda, alone over the whole closure of the solution's export. Its acceptance never stands
/// without the comparator's acceptance of the same export: a kernel checks what is there, and accepts a
/// statement replaced by another. The activity is given a package (<c>ProofVerificationPackage</c>, its
/// <c>Verification</c> <c>kernel</c>) and returns the copy's result inline (<c>ProofVerificationResult</c>),
/// as <c>Proof.Compare</c> does. It needs the toolchain and no library, and the memory its cap names.
/// </summary>
[Activity("Proof.Kernel")]
[CanRunInParallelOnClient(true)]
[RequiresResources(MinRamMb = ProofNodeNeeds.TOOLCHAIN_RAM_MB)]
[MemoryPackable]
public sealed partial class WitActivityProofKernel : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The reference it is given.</returns>
    protected override string InnerString()
    {
        return $"{Package}";
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofKernel activity)
            return false;

        return base.Is(activity, tolerance)
               && Package.Check(activity.Package);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofKernel InnerClone()
    {
        return new WitActivityProofKernel
        {
            Package = Package?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Package' argument of the activity: a <c>ProofVerificationPackage</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Package { get; init; }

    #endregion
}
