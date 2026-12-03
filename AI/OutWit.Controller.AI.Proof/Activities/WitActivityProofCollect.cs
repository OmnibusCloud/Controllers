using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: one document of a settled run, as a blob: <c>results</c> (one JSON line an item), <c>report</c>,
/// <c>integrity</c> or <c>provenance</c>.
/// </summary>
[Activity("Proof.Collect")]
[MemoryPackable]
public sealed partial class WitActivityProofCollect : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The parameters it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Run, Document }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityProofCollect activity)
            return false;

        return base.Is(activity, tolerance)
               && Run.Check(activity.Run)
               && Document.Check(activity.Document);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofCollect InnerClone()
    {
        return new WitActivityProofCollect
        {
            Run = Run?.Clone() as IWitReference,
            Document = Document?.Clone() as IWitParameter
        };
    }

    #endregion

    #region Properties

    /// <summary>The 'Run' argument: the run's ledger, a <c>Blob</c> a server's activity of this run gave.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Run { get; init; }

    /// <summary>The 'Document' argument: the document's word, a text.</summary>
    [MemoryPackAllowSerialize]
    public IWitParameter? Document { get; init; }

    #endregion
}
