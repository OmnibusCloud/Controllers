namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The head of a <c>notation</c> or <c>notation3</c> command of a module: what stands between the keyword and the first
/// <c>=&gt;</c> outside brackets (inside them stand the actions of <c>notation3</c>, which have one of their own). Lean
/// reads every string of the head as an atom (<c>strLit</c>), never as an interpolated string, and adds it to the tokens
/// it reads later text with. So each string of the head is held to the rule of an atom, and is then text to every other
/// rule, a brace in it included. A string of the term behind the head is read as in any other place.
/// </summary>
internal static class ProofLangNotationRules
{
    #region Constants

    private const char QUOTE = '"';
    private const char BLANK = ' ';
    private const string ARROW_FIRST = "=";
    private const string ARROW_SECOND = ">";

    private const string ATOM = "An atom of a notation is one token without blanks inside, of no quote, apostrophe, backtick, guillemet, backslash or of - / # % : @, and no word Lean or this check reads as a keyword: such an atom could change how later text is read.";
    private const string RAW = "An atom of a notation is written as a plain string.";

    private static readonly string[] OPENINGS = ["(", "[", "{", "\u27e8", "\u2983", "@["];
    private static readonly string[] CLOSINGS = [")", "]", "}", "\u27e9", "\u2984"];

    #endregion

    #region Functions

    /// <summary>
    /// Holds the head of a notation's command to the rule of an atom, and takes its strings as atoms.
    /// </summary>
    /// <param name="text">The text as the lexer read it.</param>
    /// <param name="head">The command's keyword.</param>
    /// <param name="end">The place behind the command's last token.</param>
    /// <param name="atoms">Takes where each atom starts, when the head has its end.</param>
    /// <returns>The first atom that breaks the rule; null when none does.</returns>
    public static ProofLangFault? Check(ProofLangText text, int head, int end, HashSet<int> atoms)
    {
        var arrow = Arrow(text, head + 1, end);
        var last = arrow < 0 ? end : arrow;
        for (var at = head + 1; at < last; at++)
        {
            var token = text.CodeToken(at);
            if (token.Kind is ProofLangTokenKind.RawString)
                return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, RAW);

            if (token.Kind is not ProofLangTokenKind.String)
                continue;

            if (!IsAtom(text.Span(token)))
                return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, ATOM);

            // Without the arrow Lean does not take the command: nothing of it is an atom, and its strings are read as any other.
            if (arrow >= 0)
                atoms.Add(token.Offset);
        }

        return null;
    }

    /// <summary>
    /// Whether a string, quotes included, is an atom no later reading of this check can disagree with Lean on: its text
    /// without the blanks around it is not empty, holds no blank and none of <see cref="ProofLangModuleWords.ATOM_REFUSED"/>,
    /// and is no word the check reads as a keyword, a modifier, a refused word or a word of Lean's terms.
    /// </summary>
    /// <param name="literal">The string as the text writes it.</param>
    /// <returns>True when it is such an atom.</returns>
    public static bool IsAtom(ReadOnlySpan<char> literal)
    {
        if (literal.Length < 2 || literal[0] != QUOTE || literal[^1] != QUOTE)
            return false;

        var atom = literal[1..^1].Trim(BLANK);
        if (atom.IsEmpty || atom.IndexOfAny(ProofLangModuleWords.ATOM_REFUSED) >= 0)
            return false;

        foreach (var unit in atom)
        {
            if (ProofLangCharacters.IsBlank(unit) || char.IsWhiteSpace(unit))
                return false;
        }

        var word = atom.ToString();
        return !ProofLangWords.COMMANDS.Contains(word) && !ProofLangWords.MODIFIERS.Contains(word) && !ProofLangWords.REFUSED.Contains(word) && !ProofLangWords.RESERVED.Contains(word)
               && word != ProofLangModuleWords.MODULE && !ProofLangModuleWords.COMMANDS.Contains(word);
    }

    #endregion

    #region Tools

    /// <summary>The place of the first <c>=</c> of the head's arrow: an <c>=</c> and a <c>&gt;</c> side by side outside brackets; -1 when there is none.</summary>
    private static int Arrow(ProofLangText text, int from, int end)
    {
        var depth = 0;
        for (var at = from; at + 1 < end; at++)
        {
            var token = text.CodeToken(at);
            if (token.Kind != ProofLangTokenKind.Symbol)
                continue;

            if (IsIn(text, token, OPENINGS))
            {
                depth++;
                continue;
            }

            if (IsIn(text, token, CLOSINGS))
            {
                depth = Math.Max(0, depth - 1);
                continue;
            }

            var next = text.CodeToken(at + 1);
            if (depth == 0 && text.IsSymbol(token, ARROW_FIRST) && text.IsSymbol(next, ARROW_SECOND) && next.Offset == token.End)
                return at;
        }

        return -1;
    }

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
