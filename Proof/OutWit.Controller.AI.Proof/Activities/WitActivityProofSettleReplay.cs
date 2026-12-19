using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: takes in what the machines returned for a round of a <c>replay</c> and settles it, and gives the run's ledger
/// with it. Every result is read once and held to the package it answers; what no machine of this version could have
/// written is refused, counted and nobody's answer. When the revision's profile settles, its <c>proof-profile/1</c> is
/// written as a blob. Nothing a machine returns ends the run; a failure of the server's own files does.
/// </summary>
[Activity("Proof.SettleReplay")]
[MemoryPackable]
public sealed partial class WitActivityProofSettleReplay : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The parameters it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Run, Step, Packages, Returned }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofSettleReplay activity)
            return false;

        return base.Is(activity, tolerance)
               && Run.Check(activity.Run)
               && Step.Check(activity.Step)
               && Packages.Check(activity.Packages)
               && Returned.Check(activity.Returned);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofSettleReplay InnerClone()
    {
        return new WitActivityProofSettleReplay
        {
            Run = Run?.Clone() as IWitReference,
            Step = Step?.Clone() as IWitParameter,
            Packages = Packages?.Clone() as IWitReference,
            Returned = Returned?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>The 'Run' argument: the run's ledger.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Run { get; init; }

    /// <summary>The 'Step' argument: the round's word, a text.</summary>
    [MemoryPackAllowSerialize]
    public IWitParameter? Step { get; init; }

    /// <summary>The 'Packages' argument: what was sent, the collection <c>Proof.PlanReplay</c> gave.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Packages { get; init; }

    /// <summary>The 'Returned' argument: what came back, the collection the fan-out gave.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Returned { get; init; }

    #endregion
}
