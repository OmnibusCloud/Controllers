using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Model.Export;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// What one entry of the namespaces an item opens may be: what stands behind <c>open</c> on one
/// line, in one of four forms. Names (<c>Nat Real</c>); <c>scoped</c> and names
/// (<c>scoped BigOperators</c>); one namespace and names of it in parentheses
/// (<c>Nat (gcd lcm)</c>); one namespace, <c>hiding</c> and names (<c>Nat hiding add</c>). Every
/// name is held to what a name a caller hands in is held to, and none may be a namespace whose
/// scoped syntax reads text by rules of its own (<see cref="ProofLangScopedReaders"/>). The words are taken apart at the
/// blanks and the parentheses, and written back with one blank between two of them.
/// </summary>
internal static class ProofLangOpenRules
{
    #region Constants

    private const char BLANK = ' ';
    private const string PARENTHESIS_OPEN = "(";
    private const string PARENTHESIS_CLOSE = ")";
    private const string SCOPED = "scoped";
    private const string HIDING = "hiding";
    private const string SCALAR = "U+{0:X4}";

    private const string TOO_LONG = "An entry of the namespaces an item opens has at most {0} bytes of UTF-8.";
    private const string CHARACTER = "An entry is one plain line: it holds no line end, no tab, and no character that a reader cannot see or that changes what a reader sees.";
    private const string EMPTY = "An entry names at least one namespace.";
    private const string SCOPED_PLACE = "`scoped` stands first in an entry, and names follow it.";
    private const string HIDING_PLACE = "`hiding` stands behind exactly one namespace, and names follow it.";
    private const string PARENTHESES_PLACE = "Names in parentheses stand behind exactly one namespace, at the end of the entry.";
    private const string PARENTHESES_OPEN = "A parenthesis of an entry is left open, or holds no name.";
    private const string PARENTHESIS_ALONE = "This parenthesis closes none.";
    private const string AFTER_PARENTHESES = "Nothing follows the names in parentheses.";
    private const string RUNNER = "This namespace holds scoped syntax that runs code written in the text (Qq's `by_elabq` and `run_tacq`). An item may not open it.";
    private const string READER = "This namespace holds scoped syntax that reads text by rules of its own, which this check cannot follow. An item may not open it.";
    private const char DOT = '.';

    #endregion

    #region Functions

    /// <summary>
    /// Holds an entry to the rules.
    /// </summary>
    /// <param name="text">The entry, without the word <c>open</c>.</param>
    /// <param name="written">The entry as the assembler writes it; empty when it is refused.</param>
    /// <returns>The refusal; null when the entry passes.</returns>
    public static ProofRefusalData? Check(string text, out string written)
    {
        written = "";
        if (text.Length > ProofLangLimits.OPEN_BYTES || Encoding.UTF8.GetByteCount(text) > ProofLangLimits.OPEN_BYTES)
            return Refusal("", ProofRefusalCodes.TEXT_TOO_LONG, string.Format(CultureInfo.InvariantCulture, TOO_LONG, ProofLangLimits.OPEN_BYTES));

        if (Character(text) is { } character)
            return character;

        var words = Words(text);
        if (words.Count == 0)
            return Refusal("", ProofRefusalCodes.SYNTAX_ERROR, EMPTY);

        if (Form(words) is { } refusal)
            return refusal;

        written = Write(words);
        return null;
    }

    #endregion

    #region Tools

    /// <summary>
    /// The first character an entry may not hold: one of the characters no text may hold, every
    /// control character among them, a line end too (an entry is one line), or half of a
    /// surrogate pair.
    /// </summary>
    private static ProofRefusalData? Character(string text)
    {
        for (var index = 0; index < text.Length; index++)
        {
            var scalar = ProofLangCharacters.ScalarAt(text, index, out var width);
            if ((char.IsSurrogate(text[index]) && width == 1) || ProofExportText.IsHidden(scalar))
                return Refusal(string.Format(CultureInfo.InvariantCulture, SCALAR, scalar), ProofRefusalCodes.CHARACTER_NOT_ALLOWED, CHARACTER);

            index += width - 1;
        }

        return null;
    }

    /// <summary>The words of an entry: what stands between blanks, and every parenthesis as a word of its own.</summary>
    private static List<string> Words(string text)
    {
        var words = new List<string>();
        var start = -1;
        for (var index = 0; index <= text.Length; index++)
        {
            var unit = index < text.Length ? text[index] : BLANK;
            var parenthesis = unit is '(' or ')';
            if (unit != BLANK && !parenthesis)
            {
                if (start < 0)
                    start = index;

                continue;
            }

            if (start >= 0)
                words.Add(text[start..index]);

            start = -1;
            if (parenthesis)
                words.Add(unit.ToString());
        }

        return words;
    }

    /// <summary>
    /// Holds the words to one of the four forms, in their order: the first word that breaks the
    /// form, or is no name where a name stands, is the refusal.
    /// </summary>
    private static ProofRefusalData? Form(List<string> words)
    {
        var open = -1;
        var closed = false;
        for (var at = 0; at < words.Count; at++)
        {
            var word = words[at];
            if (closed)
                return Refusal(word, ProofRefusalCodes.SYNTAX_ERROR, AFTER_PARENTHESES);

            if (word == PARENTHESIS_OPEN)
            {
                if (open >= 0 || at != 1 || words[0] == SCOPED)
                    return Refusal(word, ProofRefusalCodes.SYNTAX_ERROR, PARENTHESES_PLACE);

                open = at;
                continue;
            }

            if (word == PARENTHESIS_CLOSE)
            {
                if (open < 0)
                    return Refusal(word, ProofRefusalCodes.SYNTAX_ERROR, PARENTHESIS_ALONE);

                if (at == open + 1)
                    return Refusal(PARENTHESIS_OPEN, ProofRefusalCodes.SYNTAX_ERROR, PARENTHESES_OPEN);

                closed = true;
                continue;
            }

            if (word == SCOPED)
            {
                if (at != 0 || words.Count == 1)
                    return Refusal(word, ProofRefusalCodes.SYNTAX_ERROR, SCOPED_PLACE);

                continue;
            }

            if (word == HIDING)
            {
                if (at != 1 || words[0] == SCOPED || open >= 0 || at + 1 == words.Count || words.IndexOf(HIDING, at + 1) >= 0)
                    return Refusal(word, ProofRefusalCodes.SYNTAX_ERROR, HIDING_PLACE);

                continue;
            }

            if (ProofLangNameRules.Check(word) is { } name)
                return name;

            if (ProofLangScopedReaders.IsReader(word.Split(DOT)))
                return Refusal(word, ProofRefusalCodes.COMMAND_NOT_ALLOWED, READER);

            // The assembler writes each entry as an `open` line before the solution: it would turn Qq's code-running syntax on.
            if (ProofLangScopedRunners.IsRunner(word.Split(DOT)))
                return Refusal(word, ProofRefusalCodes.COMMAND_NOT_ALLOWED, RUNNER);
        }

        return open >= 0 && !closed ? Refusal(PARENTHESIS_OPEN, ProofRefusalCodes.SYNTAX_ERROR, PARENTHESES_OPEN) : null;
    }

    /// <summary>The words with one blank between two of them, and none inside the parentheses' own sides.</summary>
    private static string Write(List<string> words)
    {
        var written = new StringBuilder();
        for (var at = 0; at < words.Count; at++)
        {
            var word = words[at];
            if (at > 0 && word != PARENTHESIS_CLOSE && words[at - 1] != PARENTHESIS_OPEN)
                written.Append(BLANK);

            written.Append(word);
        }

        return written.ToString();
    }

    private static ProofRefusalData Refusal(string construct, string code, string reason)
    {
        return new ProofRefusalData { Construct = ProofExportText.Token(construct), Code = code, Reason = reason };
    }

    #endregion
}
