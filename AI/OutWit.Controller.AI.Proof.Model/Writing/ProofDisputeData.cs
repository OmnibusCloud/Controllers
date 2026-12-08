using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// One dispute of a run, as the integrity document records it: what it was about (a verification of a
/// <c>replay</c>, the index of a <c>check</c> row), why it went to three more machines, how it ended,
/// how many copies it had and, of a <c>check</c> row, the verdict it stood on before.
/// </summary>
public sealed class ProofDisputeData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not ProofDisputeData other)
            return false;

        return Verification.Is(other.Verification)
               && Index.Is(other.Index)
               && Cause.Is(other.Cause)
               && Outcome.Is(other.Outcome)
               && Copies.Is(other.Copies)
               && Before.Is(other.Before);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override ProofDisputeData Clone()
    {
        return new ProofDisputeData
        {
            Verification = Verification,
            Index = Index,
            Cause = Cause,
            Outcome = Outcome,
            Copies = Copies,
            Before = Before
        };
    }

    #endregion

    #region Properties

    /// <summary><c>verification</c>: the verification of a <c>replay</c>; empty in a <c>check</c>.</summary>
    [ToString]
    public string Verification { get; set; } = "";

    /// <summary><c>index</c>: the row of a <c>check</c>; 0 in a <c>replay</c>.</summary>
    [ToString]
    public int Index { get; set; }

    /// <summary><c>cause</c>: why it went to the dispute round.</summary>
    [ToString]
    public string Cause { get; set; } = "";

    /// <summary><c>outcome</c>: how the round ended.</summary>
    [ToString]
    public string Outcome { get; set; } = "";

    /// <summary><c>copies</c>: the copies it had, every round together.</summary>
    [ToString]
    public int Copies { get; set; }

    /// <summary>
    /// <c>before</c>: of a <c>check</c> row, the verdict of the one machine's answer the row stood on before the round,
    /// which is what decided the sample that could choose it; empty when no answer stood (the first ones differed, were
    /// too few or too many), and in a <c>replay</c>.
    /// </summary>
    [ToString]
    public string Before { get; set; } = "";

    #endregion
}
