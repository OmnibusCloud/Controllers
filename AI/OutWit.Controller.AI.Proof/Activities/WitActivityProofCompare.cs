using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// One copy of the full stage's first verification of a <c>replay</c>: the statement check, the axiom
/// audit and Lean's kernel over the whole closure, by the toolchain's comparator on the solution's export
/// against the challenge's export. The activity is given a package (<c>ProofVerificationPackage</c>, its
/// <c>Verification</c> <c>compare</c>) that names both exports' blobs, their digests, the main theorems,
/// the axiom policy and the caps, and returns the copy's result inline (<c>ProofVerificationResult</c>):
/// the node's pre-check of the export, the digests it read, how the comparator ended, its time and the
/// peak of its tree, the caps and the sandbox. It needs the toolchain and no library, and the memory
/// its cap names, which the node asks for before it fetches anything.
/// </summary>
[Activity("Proof.Compare")]
[CanRunInParallelOnClient(true)]
[RequiresResources(MinRamMb = ProofNodeNeeds.TOOLCHAIN_RAM_MB)]
[MemoryPackable]
public sealed partial class WitActivityProofCompare : WitActivityFunction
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
        if (modelBase is not WitActivityProofCompare activity)
            return false;

        return base.Is(activity, tolerance)
               && Package.Check(activity.Package);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofCompare InnerClone()
    {
        return new WitActivityProofCompare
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
