namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The head of a <c>notation</c> or <c>notation3</c> command of a module: what stands between the keyword and the first
/// <c>=&gt;</c> outside brackets. Lean adds the head's strings to the tokens it reads later text with, so each is held to
/// the rule of an atom. Only a string at the head's top level is sure to be an atom (<c>strLit</c>), never an
/// interpolated string: that one is text to every other rule, a brace in it included. A string inside brackets (the
/// actions of <c>notation3</c>, which hold terms) and a string of the term behind the head are read as in any other place.
/// </summary>
internal static class ProofLangNotationRules
{
    #region Constants

    private const char QUOTE = '"';
    private const char BLANK = ' ';
    private const string ARROW_FIRST = "=";
    private const string ARROW_SECOND = ">";

    private const string ATOM = "An atom of a notation is one name, or ends in no character of a name and holds none behind another character; no blank, quote, apostrophe, backtick, guillemet, backslash, - / # % : @; no keyword. Else it could change how later text is read.";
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
        var depth = 0;
        for (var at = head + 1; at < last; at++)
        {
            var token = text.CodeToken(at);
            if (token.Kind == ProofLangTokenKind.Symbol)
            {
                depth = IsIn(text, token, OPENINGS) ? depth + 1 : IsIn(text, token, CLOSINGS) ? Math.Max(0, depth - 1) : depth;
                continue;
            }

            if (token.Kind is ProofLangTokenKind.RawString)
                return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, RAW);

            if (token.Kind is not ProofLangTokenKind.String)
                continue;

            if (!IsAtom(text.Span(token)))
                return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, ATOM);

            // Without the arrow Lean does not take the command: nothing of it is an atom. Inside brackets a string may be a
            // term's: it keeps the rule of every string.
            if (arrow >= 0 && depth == 0)
                atoms.Add(token.Offset);
        }

        return null;
    }

    /// <summary>
    /// Whether a string, quotes included, is an atom no later reading of this check can disagree with Lean on: its text
    /// without the blanks around it is not empty, holds no blank and none of <see cref="ProofLangModuleWords.ATOM_REFUSED"/>,
    /// and is no word the check reads as a keyword, a modifier, a refused word or a word of Lean's terms. And it ends where
    /// a name of this check's reading ends: Lean takes the longest token where no name starts, and the token then ends
    /// where the atom does. An atom that is one name passes (where a name starts Lean reads the whole name, and takes the
    /// token only when it is as long); any other atom holds no character of a name behind another character, and does
    /// not end in one (<c>+x</c> would make Lean read <c>+xrun_cmd</c> as <c>+x</c> and the command <c>run_cmd</c>, where
    /// this check reads one name).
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
        if (!EndsAsAName(word))
            return false;

        return !ProofLangWords.COMMANDS.Contains(word) && !ProofLangWords.MODIFIERS.Contains(word) && !ProofLangWords.REFUSED.Contains(word) && !ProofLangWords.RESERVED.Contains(word)
               && word != ProofLangModuleWords.MODULE && !ProofLangModuleWords.COMMANDS.Contains(word);
    }

    #endregion

    #region Tools

    /// <summary>
    /// Whether an atom's token ends where a name of this check's reading ends: the atom is one name (a name's first
    /// character, then characters of a name), or it holds no character of a name behind a character that is none, and
    /// does not end in a character of a name.
    /// </summary>
    private static bool EndsAsAName(string atom)
    {
        var first = ProofLangCharacters.ScalarAt(atom, 0, out var width);
        var whole = ProofLangCharacters.IsNameStart(first);
        var previous = ProofLangCharacters.IsNameRest(first);
        var split = false;
        for (var index = width; index < atom.Length; index += width)
        {
            var scalar = ProofLangCharacters.ScalarAt(atom, index, out width);
            var name = ProofLangCharacters.IsNameRest(scalar);
            whole &= name;
            split |= name && !previous;
            previous = name;
        }

        return whole || (!split && !previous);
    }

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
