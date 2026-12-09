namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The tokens a module of a <c>replay</c> challenge may not hold, wherever they stand outside a comment and a string:
/// <list type="bullet">
/// <item>a name of native evaluation, as a word or a part of a name (<see cref="ProofLangModuleWords.NATIVE"/>);</item>
/// <item>an interpolated string (<c>s!"..."</c>, <c>m!"..."</c>, <c>f!"..."</c>): Lean reads the code between its braces
/// with every token the text's notations added, and this layer counts the braces one by one, so an atom with a brace
/// could part the two readings;</item>
/// <item>an antiquotation: <c>$</c> directly before <c>(</c>, <c>[</c>, <c>_</c>, <c>$</c>, a guillemet or a name. In a
/// notation's right-hand side Lean keeps it as code of the macro it generates, compiled and run at every use of the
/// notation; elsewhere in a term it is an error. <c>f $ x</c>, with a blank, is the application and passes.</item>
/// </list>
/// </summary>
internal static class ProofLangModuleTokens
{
    #region Constants

    private const char DOLLAR = '$';

    /// <summary>The characters behind <c>$</c> that make it an antiquotation, a name's start aside.</summary>
    private const string ANTIQUOTED = "([_$\u00ab";

    private const string NATIVE_REFUSED = "This name has Lean compile the text's own code and run it while it reads the text (native evaluation). A module of a challenge does not use it.";
    private const string INTERPOLATED_REFUSED = "A module of a challenge holds no interpolated string: Lean reads the code between its braces with the tokens the text's notations add, which this check cannot follow.";
    private const string ANTIQUOTATION_REFUSED = "A module of a challenge holds no antiquotation (`$` directly before `(`, `[`, `_`, `$` or a name): in a notation it becomes code of the text that Lean compiles and runs. Write `f $ x` with a blank.";

    #endregion

    #region Functions

    /// <summary>The fault of a token a module may not hold; null when it may.</summary>
    /// <param name="text">The text as the lexer read it.</param>
    /// <param name="at">The token's place among the tokens Lean's parser sees.</param>
    /// <returns>The fault, at the token.</returns>
    public static ProofLangFault? Fault(ProofLangText text, int at)
    {
        var token = text.CodeToken(at);
        if (token.Kind == ProofLangTokenKind.Name)
        {
            if (text.Parts(token).Any(ProofLangModuleWords.NATIVE.Contains))
                return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, NATIVE_REFUSED);

            if (text.IsIn(token, ProofLangWords.INTERPOLATING) && at + 1 < text.Code.Length && text.CodeToken(at + 1) is { Kind: ProofLangTokenKind.String or ProofLangTokenKind.StringPiece } quote
                && quote.Offset == token.End)
                return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, INTERPOLATED_REFUSED);

            return null;
        }

        if (token.Kind != ProofLangTokenKind.Symbol || !text.IsSymbol(token, "$") || token.End >= text.Text.Length)
            return null;

        var next = ProofLangCharacters.ScalarAt(text.Text, token.End, out _);
        return next == DOLLAR || (next <= char.MaxValue && ANTIQUOTED.Contains((char)next)) || ProofLangCharacters.IsNameStart(next)
            ? ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, ANTIQUOTATION_REFUSED)
            : null;
    }

    #endregion
}
