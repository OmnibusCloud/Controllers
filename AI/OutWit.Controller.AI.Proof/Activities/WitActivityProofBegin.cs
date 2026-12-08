using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: begins a <c>check</c> run. It gives the run's ledger, a blob the run's other activities on the server
/// read and write anew: the item set, the options with their defaults filled in, and later what every fan-out came
/// to. Options a run is refused for end the job here with the reason.
/// </summary>
[Activity("Proof.Begin")]
[MemoryPackable]
public sealed partial class WitActivityProofBegin : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The parameters it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Items, Options }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofBegin activity)
            return false;

        return base.Is(activity, tolerance)
               && Items.Check(activity.Items)
               && Options.Check(activity.Options);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofBegin InnerClone()
    {
        return new WitActivityProofBegin
        {
            Items = Items?.Clone() as IWitReference,
            Options = Options?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>The 'Items' argument: the item set, a <c>Blob</c> of JSON lines.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Items { get; init; }

    /// <summary>The 'Options' argument: the run's options, a <c>ProofCheckOptions</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Options { get; init; }

    #endregion
}
