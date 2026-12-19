using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: the entries a profile is made ready by on the pool ahead of a run, as a collection of strings:
/// the profile's id once for each machine that can take the preparation, for a <c>Grid.ForEach</c> over
/// <c>Proof.PrepareProfile</c>. It names no machine, and it is a plan and not a promise: a machine may be given
/// two entries and another none, which then makes the profile ready with its first package. The job ends with
/// the reason when the profile is not the controller's, when the host cannot say how many machines there are,
/// and when there is none.
/// </summary>
[Activity("Proof.PlanPreparations")]
[MemoryPackable]
public sealed partial class WitActivityProofPlanPreparations : WitActivityFunction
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
        if (modelBase is not WitActivityProofPlanPreparations activity)
            return false;

        return base.Is(activity, tolerance)
               && Profile.Check(activity.Profile);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofPlanPreparations InnerClone()
    {
        return new WitActivityProofPlanPreparations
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
