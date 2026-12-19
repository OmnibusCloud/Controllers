using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// One thing a run's documents say that does not hold across them (<see cref="VisionDocumentsValidator"/>):
/// the rule, by its fixed word, and a sentence that names what differs. Never more of a document's text
/// than a word of the documents' own lists, a number or a shard's name. A host-side value: it never travels.
/// </summary>
public sealed class VisionViolationData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionViolationData other)
            return false;

        return Rule.Is(other.Rule)
               && Detail.Is(other.Detail);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionViolationData Clone()
    {
        return new VisionViolationData
        {
            Rule = Rule,
            Detail = Detail
        };
    }

    #endregion

    #region Properties

    /// <summary>The rule: one of <see cref="VisionDocumentsValidator.RULES"/>.</summary>
    [ToString]
    public string Rule { get; init; } = "";

    /// <summary>What does not hold.</summary>
    [ToString]
    public string Detail { get; init; } = "";

    #endregion
}
