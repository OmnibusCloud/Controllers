namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// One stretch of a Lean text: its kind and its place. The tokens of a text, in order, are the
/// text: every character belongs to exactly one.
/// </summary>
/// <param name="Kind">What the stretch is.</param>
/// <param name="Offset">Where it starts in the text.</param>
/// <param name="Length">How many units of the text it takes.</param>
/// <param name="Line">The line it starts on (the first line is 1).</param>
/// <param name="Unsure">
/// Whether Lean may read the stretch otherwise than this token says, by something the text alone
/// does not tell: a string with a brace, which is text or code by the command that holds it; an
/// apostrophe behind a symbol, which is part of a notation or the start of a character literal by
/// what the file imports; a comment directly behind a symbol, which a notation that ends in a
/// dash or a slash would take the opening of. A text with such a token is read to its end, and
/// is not accepted.
/// </param>
internal readonly record struct ProofLangToken(ProofLangTokenKind Kind, int Offset, int Length, int Line, bool Unsure = false)
{
    #region Properties

    /// <summary>Where the stretch ends: the place after its last unit.</summary>
    public int End => Offset + Length;

    /// <summary>Whether the stretch is a blank or a comment that Lean skips between tokens.</summary>
    public bool IsSkipped => Kind is ProofLangTokenKind.Blank or ProofLangTokenKind.LineComment or ProofLangTokenKind.BlockComment or ProofLangTokenKind.ModuleDoc;

    /// <summary>Whether the stretch hides its text from Lean's reading of words: a comment, a string, a character, a name behind a backtick.</summary>
    public bool IsText => Kind is ProofLangTokenKind.LineComment or ProofLangTokenKind.BlockComment or ProofLangTokenKind.DocComment or ProofLangTokenKind.ModuleDoc
        or ProofLangTokenKind.String or ProofLangTokenKind.StringPiece or ProofLangTokenKind.RawString or ProofLangTokenKind.Character or ProofLangTokenKind.NameLiteral;

    #endregion
}
