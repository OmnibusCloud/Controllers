namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// Tells the class of an error by the opening words of Lean's message, case aside, and by the
/// hint Lean adds when a name is unknown. The table is what the first errors of the golden set
/// open with on the pinned profile (Lean 4.36.0, Mathlib v4.36.0); a message it does not name is
/// <see cref="ProofCheckErrorKind.Other"/>, among them Lean's own sentence of a budget reached,
/// which the verdict <c>budget</c> says already.
/// </summary>
internal static class ProofCheckErrorKinds
{
    #region Constants

    /// <summary>What a tactic named between backticks says when it changed nothing (<c>`field_simp` made no progress</c>).</summary>
    private const string NO_PROGRESS = "` made no progress";

    /// <summary>The hint Lean adds to an error about a name it does not know (<c>Function expected at x ... The identifier `x` is unknown</c>).</summary>
    private const string IDENTIFIER_HINT = "The identifier `";

    private const string UNKNOWN_HINT = "` is unknown";

    private static readonly (string Opening, ProofCheckErrorKind Kind)[] OPENINGS =
    [
        ("unknown identifier", ProofCheckErrorKind.UnknownIdentifier),
        ("unknown constant", ProofCheckErrorKind.UnknownIdentifier),
        ("type mismatch", ProofCheckErrorKind.TypeMismatch),
        ("application type mismatch", ProofCheckErrorKind.TypeMismatch),
        ("unsolved goals", ProofCheckErrorKind.UnsolvedGoals),
        ("no goals to be solved", ProofCheckErrorKind.TacticFailed),
        ("goal was closed before the tactic", ProofCheckErrorKind.TacticFailed),
        ("tactic `", ProofCheckErrorKind.TacticFailed),
        ("tactic '", ProofCheckErrorKind.TacticFailed),
        ("linarith failed", ProofCheckErrorKind.TacticFailed),
        ("nlinarith failed", ProofCheckErrorKind.TacticFailed),
        ("simp made no progress", ProofCheckErrorKind.TacticFailed),
        ("dsimp made no progress", ProofCheckErrorKind.TacticFailed),
        ("omega could not prove the goal", ProofCheckErrorKind.TacticFailed),
        ("norm_num failed", ProofCheckErrorKind.TacticFailed),
        ("positivity failed", ProofCheckErrorKind.TacticFailed),
        ("ring failed", ProofCheckErrorKind.TacticFailed),
        ("ring_nf failed", ProofCheckErrorKind.TacticFailed),
        ("decide failed", ProofCheckErrorKind.TacticFailed),
        ("the rfl tactic failed", ProofCheckErrorKind.TacticFailed),
        ("unexpected token", ProofCheckErrorKind.Syntax),
        ("unexpected identifier", ProofCheckErrorKind.Syntax),
        ("unexpected end of input", ProofCheckErrorKind.Syntax)
    ];

    #endregion

    #region Functions

    /// <summary>
    /// The class of an error.
    /// </summary>
    /// <param name="message">Lean's message, as it came (cut to a bound).</param>
    /// <returns>The class.</returns>
    public static ProofCheckErrorKind Of(string message)
    {
        var text = message.AsSpan().TrimStart();
        foreach (var (opening, kind) in OPENINGS)
        {
            if (text.StartsWith(opening, StringComparison.OrdinalIgnoreCase))
                return kind;
        }

        var end = text.IndexOf('\n');
        var line = end >= 0 ? text[..end] : text;
        if (line.StartsWith("`", StringComparison.Ordinal) && line.Contains(NO_PROGRESS, StringComparison.Ordinal))
            return ProofCheckErrorKind.TacticFailed;

        var hint = text.IndexOf(IDENTIFIER_HINT, StringComparison.Ordinal);
        if (hint >= 0 && text[hint..].Contains(UNKNOWN_HINT, StringComparison.Ordinal))
            return ProofCheckErrorKind.UnknownIdentifier;

        return ProofCheckErrorKind.Other;
    }

    #endregion
}
