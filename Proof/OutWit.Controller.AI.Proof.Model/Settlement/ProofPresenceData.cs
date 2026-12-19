using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// What the documents' contract demands of one member for a state: that it is null, an empty list, a
/// stage <c>not_run</c>, a dimension <c>not_checked</c>, or <c>none</c>. The member is named by its
/// path in the document (<c>versions.profile</c>, <c>stages.full</c>, ...).
/// </summary>
public sealed class ProofPresenceData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofPresenceData other)
            return false;

        return Member.Is(other.Member)
               && Demand.Is(other.Demand);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofPresenceData Clone()
    {
        return new ProofPresenceData
        {
            Member = Member,
            Demand = Demand
        };
    }

    #endregion

    #region Properties

    /// <summary>The member, by its path in the document.</summary>
    [ToString]
    public string Member { get; set; } = "";

    /// <summary>What it must be: <c>null</c>, <c>empty</c>, <c>not_run</c>, <c>not_checked</c> or <c>none</c>.</summary>
    [ToString]
    public string Demand { get; set; } = "";

    #endregion
}
