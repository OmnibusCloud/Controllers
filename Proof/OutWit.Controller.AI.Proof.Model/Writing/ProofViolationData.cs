using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// One thing a run's documents say that does not hold across them (<see cref="ProofDocumentsValidator"/>):
/// the rule, by its fixed word, and a sentence that names the member by its path. Never more of a
/// document's text than a word of the documents' own lists.
/// </summary>
public sealed class ProofViolationData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofViolationData other)
            return false;

        return Rule.Is(other.Rule)
               && Detail.Is(other.Detail);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofViolationData Clone()
    {
        return new ProofViolationData
        {
            Rule = Rule,
            Detail = Detail
        };
    }

    #endregion

    #region Properties

    /// <summary>The rule: one of the validator's fixed words.</summary>
    [ToString]
    public string Rule { get; set; } = "";

    /// <summary>What does not hold, naming the member by its path.</summary>
    [ToString]
    public string Detail { get; set; } = "";

    #endregion
}
