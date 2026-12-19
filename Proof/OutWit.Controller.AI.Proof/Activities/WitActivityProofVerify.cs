using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// One copy of either verification of a <c>replay</c>'s full stage, as its package asks: <c>compare</c> (the
/// toolchain's comparator: the statement check, the axiom audit and Lean's kernel over the whole closure) or
/// <c>kernel</c> (nanoda alone on the export), the same work as <c>Proof.Compare</c> and <c>Proof.Kernel</c> do. It lets
/// one fan-out send both verifications, so that they run at once. A machine takes it with the memory the larger of
/// the two asks of a machine.
/// </summary>
[Activity("Proof.Verify")]
[CanRunInParallelOnClient(true)]
[RequiresResources(MinRamMb = ProofNodeNeeds.TOOLCHAIN_RAM_MB)]
[MemoryPackable]
public sealed partial class WitActivityProofVerify : WitActivityFunction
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
        if (modelBase is not WitActivityProofVerify activity)
            return false;

        return base.Is(activity, tolerance)
               && Package.Check(activity.Package);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofVerify InnerClone()
    {
        return new WitActivityProofVerify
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
