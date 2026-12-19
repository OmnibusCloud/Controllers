using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// A replay profile made on a node for a Mathlib revision: the revision's official Lean release, by the SHA-256 GitHub
/// states for it, and Mathlib's own cache tool at the revision, with its home and caches in the job's folder; the
/// compiled files unpacked by the revision's <c>leantar</c> into the node's store. The activity is given the revision
/// (<c>ProofProfileRequest</c>) and returns the profile's document as a blob, with what it took
/// (<c>ProofProfileMade</c>): the key, SHA-256 and size of every packed file, and the environment's manifest. Two
/// copies on two machines make equal documents when they received the same bytes from Mathlib's cache.
/// </summary>
[Activity("Proof.MakeProfile")]
[CanRunInParallelOnClient(true)]
[RequiresResources(MinRamMb = ProofNodeNeeds.TOOLCHAIN_RAM_MB)]
[MemoryPackable]
public sealed partial class WitActivityProofMakeProfile : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The reference it is given.</returns>
    protected override string InnerString()
    {
        return $"{Request}";
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofMakeProfile activity)
            return false;

        return base.Is(activity, tolerance)
               && Request.Check(activity.Request);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofMakeProfile InnerClone()
    {
        return new WitActivityProofMakeProfile
        {
            Request = Request?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Request' argument of the activity: a <c>ProofProfileRequest</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Request { get; init; }

    #endregion
}
