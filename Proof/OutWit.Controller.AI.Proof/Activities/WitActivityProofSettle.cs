using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: settles a run once its last fan-out is in. Every row of the set is settled from the run's ledger, the
/// four documents are written, held to each other and to the rules of their contract, and stored; a document that
/// does not hold ends the job in words. It gives a ledger that names the documents and holds no answer any more.
/// </summary>
[Activity("Proof.Settle")]
[MemoryPackable]
public sealed partial class WitActivityProofSettle : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The parameters it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Run }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofSettle activity)
            return false;

        return base.Is(activity, tolerance)
               && Run.Check(activity.Run);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofSettle InnerClone()
    {
        return new WitActivityProofSettle
        {
            Run = Run?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>The 'Run' argument: the run's ledger, a <c>Blob</c> a server's activity of this run gave.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Run { get; init; }

    #endregion
}
