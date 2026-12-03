using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: takes in what the machines returned for a fan-out, and gives the run's ledger with it. Every result
/// is read once and held to the package it answers; what no machine of this version could have written is refused,
/// counted and nobody's answer. Nothing a machine returns ends the run; a failure of the server's own files does,
/// and the activity can be run again.
/// </summary>
[Activity("Proof.Take")]
[MemoryPackable]
public sealed partial class WitActivityProofTake : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The parameters it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Run, FanOut, Packages, Returned }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofTake activity)
            return false;

        return base.Is(activity, tolerance)
               && Run.Check(activity.Run)
               && FanOut.Check(activity.FanOut)
               && Packages.Check(activity.Packages)
               && Returned.Check(activity.Returned);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofTake InnerClone()
    {
        return new WitActivityProofTake
        {
            Run = Run?.Clone() as IWitReference,
            FanOut = FanOut?.Clone() as IWitParameter,
            Packages = Packages?.Clone() as IWitReference,
            Returned = Returned?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>The 'Run' argument: the run's ledger, a <c>Blob</c> a server's activity of this run gave.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Run { get; init; }

    /// <summary>The 'FanOut' argument: the fan-out's word, a text: <c>items</c> or one of <c>Proof.Plan</c>'s.</summary>
    [MemoryPackAllowSerialize]
    public IWitParameter? FanOut { get; init; }

    /// <summary>The 'Packages' argument: what was sent, the <c>ProofBatchCollection</c> the fan-out ran over.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Packages { get; init; }

    /// <summary>The 'Returned' argument: what came back, the <c>ProofResultBatchCollection</c> the fan-out gave.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Returned { get; init; }

    #endregion
}
