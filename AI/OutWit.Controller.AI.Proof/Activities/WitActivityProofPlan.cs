using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: the packages of the run's next fan-out, as a collection of references to blobs, made of the run's
/// ledger alone. The word names the fan-out: <c>repairs</c> (the items without an answer), <c>rechecks</c> (the
/// sample of settled answers that rest on one machine), <c>disputes</c> (the items whose copies differ or are
/// short), <c>challenges</c> (the challenges of the accepted items to confirm), <c>rechallenges</c> (those whose
/// copies differ or are short), <c>confirmations</c>, <c>reconfirmations</c> (those whose copies differ or are short),
/// or <c>reviews</c> (the accepted items whose export the confirmations refused at the pre-check). There are none when
/// there is nothing to send. The first fan-out is <c>Proof.Split</c>'s.
/// </summary>
[Activity("Proof.Plan")]
[MemoryPackable]
public sealed partial class WitActivityProofPlan : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The parameters it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Run, FanOut }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofPlan activity)
            return false;

        return base.Is(activity, tolerance)
               && Run.Check(activity.Run)
               && FanOut.Check(activity.FanOut);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofPlan InnerClone()
    {
        return new WitActivityProofPlan
        {
            Run = Run?.Clone() as IWitReference,
            FanOut = FanOut?.Clone() as IWitParameter
        };
    }

    #endregion

    #region Properties

    /// <summary>The 'Run' argument: the run's ledger, a <c>Blob</c> a server's activity of this run gave.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Run { get; init; }

    /// <summary>The 'FanOut' argument: the fan-out's word, a text.</summary>
    [MemoryPackAllowSerialize]
    public IWitParameter? FanOut { get; init; }

    #endregion
}
