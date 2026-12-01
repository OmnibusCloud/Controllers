namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// Tells the class of an error by the opening words of Lean's message, case aside. The table is
/// what the golden set's first errors open with on the pinned profile; a message it does not
/// name is <see cref="ProofCheckErrorKind.Other"/>.
/// </summary>
internal static class ProofCheckErrorKinds
{
    #region Constants

    private static readonly (string Opening, ProofCheckErrorKind Kind)[] OPENINGS =
    [
        ("unknown identifier", ProofCheckErrorKind.UnknownIdentifier),
        ("unknown constant", ProofCheckErrorKind.UnknownIdentifier),
        ("type mismatch", ProofCheckErrorKind.TypeMismatch),
        ("application type mismatch", ProofCheckErrorKind.TypeMismatch),
        ("unsolved goals", ProofCheckErrorKind.UnsolvedGoals),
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
        ("tactic '", ProofCheckErrorKind.TacticFailed),
        ("unexpected token", ProofCheckErrorKind.Syntax),
        ("unexpected identifier", ProofCheckErrorKind.Syntax),
        ("unexpected end of input", ProofCheckErrorKind.Syntax)
    ];

    #endregion

    #region Functions

    /// <summary>
    /// The class of an error.
    /// </summary>
    /// <param name="message">Lean's message, as it came.</param>
    /// <returns>The class.</returns>
    public static ProofCheckErrorKind Of(string message)
    {
        var text = message.AsSpan().TrimStart();
        foreach (var (opening, kind) in OPENINGS)
        {
            if (text.StartsWith(opening, StringComparison.OrdinalIgnoreCase))
                return kind;
        }

        return ProofCheckErrorKind.Other;
    }

    #endregion
}
