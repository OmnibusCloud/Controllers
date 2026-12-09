using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: the packages of a <c>replay</c>'s next round, made of the run's ledger alone, as a collection of the step's
/// packages. The word names the round: a step (<c>profile</c>, <c>challenge</c>, <c>export</c>, <c>modules</c>, <c>full</c>),
/// or a step followed by <c>again</c> for its packages whose answers were short or differed. There are none when there is
/// nothing to send.
/// </summary>
[Activity("Proof.PlanReplay")]
[MemoryPackable]
public sealed partial class WitActivityProofPlanReplay : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The parameters it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Run, Step }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofPlanReplay activity)
            return false;

        return base.Is(activity, tolerance)
               && Run.Check(activity.Run)
               && Step.Check(activity.Step);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofPlanReplay InnerClone()
    {
        return new WitActivityProofPlanReplay
        {
            Run = Run?.Clone() as IWitReference,
            Step = Step?.Clone() as IWitParameter
        };
    }

    #endregion

    #region Properties

    /// <summary>The 'Run' argument: the run's ledger, a <c>Blob</c> a server's activity of this run gave.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Run { get; init; }

    /// <summary>The 'Step' argument: the round's word, a text.</summary>
    [MemoryPackAllowSerialize]
    public IWitParameter? Step { get; init; }

    #endregion
}
