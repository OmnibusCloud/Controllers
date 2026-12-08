using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// What one row of a <c>check</c> run's results is written from: the item's place, id and tags,
/// whether the re-check sample chose it, its settled state (the settlement makes every word of the
/// row from it), the row the node returned for the copy that gave the settled answer (the first
/// error, the axioms, the heartbeats, the accepted export's digest), and for a row the set refused
/// the refusal. A host-side value: it never travels.
/// </summary>
public sealed class ProofResultsRowData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofResultsRowData other)
            return false;

        return Index.Is(other.Index)
               && Id.Is(other.Id)
               && Tags.Is(other.Tags)
               && Sample.Is(other.Sample)
               && SharedExport.Is(other.SharedExport)
               && State.Check(other.State)
               && Answer.Check(other.Answer)
               && Refusal.Check(other.Refusal);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofResultsRowData Clone()
    {
        return new ProofResultsRowData
        {
            Index = Index,
            Id = Id,
            Tags = Tags,
            Sample = Sample,
            SharedExport = SharedExport,
            State = State.Clone(),
            Answer = Answer?.Clone(),
            Refusal = Refusal?.Clone()
        };
    }

    #endregion

    #region Properties

    /// <summary>The item's place in the set from 0, refused items counted, blank lines not.</summary>
    [ToString]
    public int Index { get; set; }

    /// <summary>The item's id; empty for a refused line whose id could not be read.</summary>
    [ToString]
    public string Id { get; set; } = "";

    /// <summary>The item's tags, passed through.</summary>
    public string Tags { get; set; } = "";

    /// <summary>
    /// The purpose of the sample of re-checks that chose the row (<see cref="Settlement.ProofSample.RECHECK"/>,
    /// <see cref="Settlement.ProofSample.RECHECK_ACCEPTED"/>); empty when none did.
    /// </summary>
    [ToString]
    public string Sample { get; set; } = "";

    /// <summary>Whether the row was re-checked, without a sample choosing it, because another row's settled export is its own.</summary>
    [ToString]
    public bool SharedExport { get; set; }

    /// <summary>The row's settled state.</summary>
    public ProofRowStateData State { get; set; } = new();

    /// <summary>The row the node returned for the copy that gave the settled answer; null when no node answered.</summary>
    public ProofResultData? Answer { get; set; }

    /// <summary>The refusal of a row the set refused; null otherwise.</summary>
    public ProofRefusalData? Refusal { get; set; }

    #endregion
}
