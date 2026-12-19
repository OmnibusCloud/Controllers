using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: empties the collection of what a fan-out returned, once the run is settled (<c>returned =
/// Proof.Forget(returned);</c>). Such a collection holds the results in the order the platform kept them, one
/// machine's after another's, each with the ticket of its package: what the documents hold back. The submitter of a
/// finished job can read its variables, so the script leaves it empty.
/// </summary>
[Activity("Proof.Forget")]
[MemoryPackable]
public sealed partial class WitActivityProofForget : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The parameters it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Results }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofForget activity)
            return false;

        return base.Is(activity, tolerance)
               && Results.Check(activity.Results);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofForget InnerClone()
    {
        return new WitActivityProofForget
        {
            Results = Results?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>
    /// The 'Results' argument: the variable to empty, a <c>ProofResultBatchCollection</c>, which the call is
    /// assigned back to.
    /// </summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Results { get; init; }

    #endregion
}
