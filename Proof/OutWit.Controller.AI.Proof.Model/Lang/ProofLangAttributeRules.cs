namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The lists of attributes of every text: a list opens at <c>@[</c> and at the bracket behind the word
/// <c>attribute</c>, and closes with its bracket; it is a list of entries parted by commas outside the brackets an entry
/// opens. Every entry starts with the name of an attribute of the allow-list (<see cref="ProofLangWords.ATTRIBUTES"/>),
/// with at most one <c>local</c> or <c>scoped</c> before it: an attribute off the list can register code of the text that
/// Lean runs later in the same text (an elaborator of the command behind a solution, a delaborator, a macro). What
/// follows the name is the attribute's own arguments, which its own syntax reads; a refused word among them is refused as
/// in every text. A list nested in another is a list of its own, held the same way; one that is never closed reaches to
/// the end of the text.
/// </summary>
internal static class ProofLangAttributeRules
{
    #region Constants

    private const string ATTRIBUTES_OPEN = "@[";
    private const string BRACKET_OPEN = "[";
    private const string COMMA = ",";

    private const string NOT_ALLOWED = "A text uses only the attributes `simp`, `instance`, `reducible`, `implicit_reducible`, `expose`, `fun_prop`, `mk_iff`, `nolint` and `ext`, with `local` or `scoped` before one or not: others can register code of the text that Lean runs later. This entry names another, or erases one.";

    /// <summary>The reason of an attribute of <see cref="ProofLangWords.REFUSED_ATTRIBUTES"/>, wherever it stands in a list.</summary>
    public const string REFUSED = "This attribute puts compiled code in place of a definition, or runs a definition when a module is loaded. It is refused in every list of attributes.";

    /// <summary>The brackets that open something inside a list: round, square, curly, angle, strict implicit.</summary>
    private static readonly string[] OPENINGS = ["(", "[", "{", "\u27e8", "\u2983"];

    /// <summary>The brackets that close a list or what was opened inside it.</summary>
    private static readonly string[] CLOSINGS = [")", "]", "}", "\u27e9", "\u2984"];

    #endregion

    #region Functions

    /// <summary>
    /// The first entry of a list of attributes that names no attribute of the allow-list.
    /// </summary>
    /// <param name="text">The text as the lexer read it.</param>
    /// <returns>The fault at the entry's first token after its <c>local</c> or <c>scoped</c>; null when every entry passes.</returns>
    public static ProofLangFault? First(ProofLangText text)
    {
        // Each level open: whether it is a list of attributes, and whether its next token starts an entry.
        var levels = new List<(bool IsList, bool Expecting)>();
        var kinded = false;
        for (var at = 0; at < text.Code.Length; at++)
        {
            var token = text.CodeToken(at);
            var top = levels.Count - 1;
            if (top >= 0 && levels[top] is { IsList: true, Expecting: true })
            {
                // An entry's first token: a kind once, then the attribute's name.
                if (!kinded && text.IsWord(token) && text.IsIn(token, ProofLangModuleWords.SCOPE_MODIFIERS))
                {
                    kinded = true;
                    continue;
                }

                if (!text.IsWord(token) || !text.IsIn(token, ProofLangWords.ATTRIBUTES))
                    return ProofLangRules.Fault(token, ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED, text.IsWord(token) && text.IsIn(token, ProofLangWords.REFUSED_ATTRIBUTES) ? REFUSED : NOT_ALLOWED);

                levels[top] = (true, false);
                kinded = false;
                continue;
            }

            if (token.Kind != ProofLangTokenKind.Symbol)
                continue;

            if (text.IsSymbol(token, ATTRIBUTES_OPEN) || (text.IsSymbol(token, BRACKET_OPEN) && at > 0 && text.IsWord(text.CodeToken(at - 1), ProofLangWords.ATTRIBUTE)))
                levels.Add((true, true));
            else if (IsIn(text, token, OPENINGS))
                levels.Add((false, false));
            else if (IsIn(text, token, CLOSINGS) && levels.Count > 0)
                levels.RemoveAt(top);
            else if (top >= 0 && levels[top].IsList && text.IsSymbol(token, COMMA))
                levels[top] = (true, true);
        }

        return null;
    }

    #endregion

    #region Tools

    private static bool IsIn(ProofLangText text, ProofLangToken token, string[] symbols)
    {
        foreach (var symbol in symbols)
        {
            if (text.IsSymbol(token, symbol))
                return true;
        }

        return false;
    }

    #endregion
}
