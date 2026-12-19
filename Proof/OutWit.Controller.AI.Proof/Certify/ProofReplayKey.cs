using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// What two copies of one verification of a <c>replay</c> are compared by: four parts, each a canonical text of what the
/// copy answered. Times, memory, the sandbox and the platform are never in it. Two copies agree when every part is
/// equal; where they differ, the first part that differs, in the order of <see cref="Cause"/>, says the dispute's cause.
/// </summary>
/// <param name="Outcome">What the copy came to: its outcome and its refusal, and what is part of them (a module's rows, a profile's counts, a statement check's message).</param>
/// <param name="Precheck">The structural pre-check's verdict and counts; empty where there is none.</param>
/// <param name="Digests">The input and output digests the copy names.</param>
/// <param name="Audit">The audited axioms, sorted; empty where there are none.</param>
internal readonly record struct ProofReplayKey(string Outcome, string Precheck, string Digests, string Audit)
{
    #region Functions

    /// <summary>
    /// The dispute's cause of two keys that differ: other digests first (the copies worked on other things), then the
    /// pre-check, then the outcome, then the audited axioms alone.
    /// </summary>
    /// <param name="first">One key.</param>
    /// <param name="second">The other.</param>
    /// <returns>A cause of <see cref="ProofRunWords.DISPUTE_CAUSES"/>; null when they are equal.</returns>
    public static string? Cause(ProofReplayKey first, ProofReplayKey second)
    {
        if (first.Digests != second.Digests)
            return ProofRunWords.DIGESTS_DIFFER;

        if (first.Precheck != second.Precheck)
            return ProofRunWords.PRECHECK_DIFFERS;

        if (first.Outcome != second.Outcome)
            return ProofRunWords.OUTCOMES_DIFFER;

        return first.Audit != second.Audit ? ProofRunWords.AUDIT_DIFFERS : null;
    }

    /// <summary>An order of keys by their parts, the same on every run.</summary>
    /// <param name="first">One key.</param>
    /// <param name="second">The other.</param>
    /// <returns>Less than zero, zero, or more.</returns>
    public static int Order(ProofReplayKey first, ProofReplayKey second)
    {
        var order = string.CompareOrdinal(first.Digests, second.Digests);
        if (order == 0)
            order = string.CompareOrdinal(first.Precheck, second.Precheck);

        if (order == 0)
            order = string.CompareOrdinal(first.Outcome, second.Outcome);

        return order == 0 ? string.CompareOrdinal(first.Audit, second.Audit) : order;
    }

    #endregion
}
