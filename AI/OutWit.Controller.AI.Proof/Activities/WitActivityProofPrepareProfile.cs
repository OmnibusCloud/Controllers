using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Makes the controller's profile ready on a node ahead of a run: the toolchain and the library fetched,
/// unpacked and verified, the controller's own programs built. The activity is given the profile's id (a
/// <c>String</c>; empty: the controller's own) and returns what it took (<c>ProofPreparation</c>). A node that
/// holds the profile answers at once; one that can never hold a process of it is made ready for
/// confirmations, which need the toolchain alone.
/// </summary>
[Activity("Proof.PrepareProfile")]
[RequiresResources(MinRamMb = ProofNodeNeeds.TOOLCHAIN_RAM_MB)]
[MemoryPackable]
public sealed partial class WitActivityProofPrepareProfile : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The reference it is given.</returns>
    protected override string InnerString()
    {
        return $"{Profile}";
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofPrepareProfile activity)
            return false;

        return base.Is(activity, tolerance)
               && Profile.Check(activity.Profile);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofPrepareProfile InnerClone()
    {
        return new WitActivityProofPrepareProfile
        {
            Profile = Profile?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Profile' argument of the activity: a <c>String</c>, or a value.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Profile { get; init; }

    #endregion
}
