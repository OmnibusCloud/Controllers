using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// The node's primitive of a check: a node checks a package of proofs. The activity is given a reference
/// (<c>ProofBatch</c>, its <c>Verification</c> <c>check</c> or <c>recheck</c>); the node makes the profile
/// ready when it does not hold it, downloads the package's blob, elaborates every item under its budget
/// and its caps, compares its theorem with its challenge, exports the accepted ones, each into a blob of
/// its own, writes a row of every item to a blob and returns the reference to it
/// (<c>ProofResultBatch</c>). A function of its input: a retry or a copy elsewhere is safe. A node starts
/// every package of its share together so that the blobs arrive ahead of the work; all its processes of
/// the profile share one admission by the machine's memory and cores. The planner sends it to machines
/// of 15 GiB at least: what a machine sold as 16 GB reports, and the least that holds the profile with
/// a system beside it.
/// </summary>
[Activity("Proof.CheckBatch")]
[CanRunInParallelOnClient(true)]
[RequiresResources(MinRamMb = ProofNodeNeeds.PROFILE_RAM_MB)]
[MemoryPackable]
public sealed partial class WitActivityProofCheckBatch : WitActivityFunction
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
        if (modelBase is not WitActivityProofCheckBatch activity)
            return false;

        return base.Is(activity, tolerance)
               && Package.Check(activity.Package);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofCheckBatch InnerClone()
    {
        return new WitActivityProofCheckBatch
        {
            Package = Package?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Package' argument of the activity: a <c>ProofBatch</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Package { get; init; }

    #endregion
}
