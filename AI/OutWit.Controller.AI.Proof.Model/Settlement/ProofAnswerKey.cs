namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// What two answers to one item are compared by: the verdict, the axioms, and for an accepted item the SHA-256 of
/// its export. Heartbeats, seconds, messages and the path of the process are never compared. Every comparison of
/// two answers of a <c>check</c> run is this one.
/// </summary>
/// <param name="Verdict">The verdict; empty when there is no answer to compare.</param>
/// <param name="Axioms">The axioms, one a line, in the order of the answer (a row's are sorted).</param>
/// <param name="ExportSha256">The export of an accepted item; empty when its machine could not make or deliver one.</param>
public readonly record struct ProofAnswerKey(string Verdict, string Axioms, string ExportSha256)
{
    #region Functions

    /// <summary>The key of a node's row.</summary>
    /// <param name="row">The row.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentNullException">There is no row.</exception>
    public static ProofAnswerKey Of(ProofResultData row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new ProofAnswerKey(row.Verdict, string.Join('\n', row.Axioms), row.Verdict == ProofResultWords.ACCEPTED ? row.ExportSha256 ?? "" : "");
    }

    /// <summary>The key of a settled answer.</summary>
    /// <param name="answer">The answer.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentNullException">There is no answer.</exception>
    public static ProofAnswerKey Of(ProofRowAnswerData answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        return new ProofAnswerKey(answer.Verdict, string.Join('\n', answer.Axioms), answer.Verdict == ProofResultWords.ACCEPTED ? answer.ExportSha256 : "");
    }

    /// <summary>
    /// Whether two answers cannot both be right. Unequal answers are not always that: of two that accept an item,
    /// one may come without its export, which says nothing against the other's.
    /// </summary>
    /// <param name="other">The other answer's key.</param>
    /// <returns>True when they cannot.</returns>
    public bool Contradicts(ProofAnswerKey other)
    {
        return Verdict != other.Verdict || Axioms != other.Axioms || (ExportSha256.Length > 0 && other.ExportSha256.Length > 0 && ExportSha256 != other.ExportSha256);
    }

    /// <summary>
    /// Whether two answers stand on either side of the budget: the heartbeats of an item differ by a few from one
    /// run to the next, so near its budget the answer may fall either way, and neither machine has lied.
    /// </summary>
    /// <param name="other">The other answer's key.</param>
    /// <returns>True when one of them says that the budget ran out and the other does not.</returns>
    public bool IsFlip(ProofAnswerKey other)
    {
        return (Verdict == ProofResultWords.BUDGET) != (other.Verdict == ProofResultWords.BUDGET);
    }

    /// <summary>Whether an answer is a lie once another one is the settled answer: it contradicts it, and is no flip.</summary>
    /// <param name="settled">The settled answer's key.</param>
    /// <returns>True for a lie.</returns>
    public bool IsLieAgainst(ProofAnswerKey settled)
    {
        return Contradicts(settled) && !IsFlip(settled);
    }

    #endregion
}
