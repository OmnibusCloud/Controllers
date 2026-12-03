using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: the packages a run sends first, as a collection of references to blobs: the taken items of a set
/// dealt over them in the set's order. How many there are depends on how many items were taken and on nothing
/// else, so they are the packages the preflight said, and every package carries the run's options as they were
/// resolved. Options a run would be refused for, and a set without a row, end the job with the reason; a set
/// whose every row is refused makes no package.
/// </summary>
[Activity("Proof.Split")]
[MemoryPackable]
public sealed partial class WitActivityProofSplit : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The references it is given.</returns>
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
        if (modelBase is not WitActivityProofSplit activity)
            return false;

        return base.Is(activity, tolerance)
               && Items.Check(activity.Items)
               && Options.Check(activity.Options);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofSplit InnerClone()
    {
        return new WitActivityProofSplit
        {
            Items = Items?.Clone() as IWitReference,
            Options = Options?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Items' argument of the activity: the item set: a <c>Blob</c> of JSON lines.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Items { get; init; }

    /// <summary>Reference to the 'Options' argument of the activity: the run's options: a <c>ProofCheckOptions</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Options { get; init; }

    #endregion
}
