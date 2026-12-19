using System.Collections.Frozen;

namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The shapes of the two texts of a <c>check</c> item. A challenge is exactly one command:
/// <c>theorem name ... := sorry</c> or <c>... := by sorry</c>, with at most a documentation
/// comment before it. A solution is a proof body, or exactly one declaration <c>theorem</c> or
/// <c>lemma</c> of the challenge's name, with at most a documentation comment before it; which
/// of the two it is, its first token decides.
/// </summary>
internal static class ProofLangItemRules
{
    #region Constants

    private const string ASSIGN = ":=";
    private const char DOT = '.';
    private const int NONE = -1;

    /// <summary>The brackets a binder, a structure, an argument or a tuple opens: round, square, curly, angle, strict implicit, and the list of attributes.</summary>
    private static readonly string[] OPENINGS = ["(", "[", "{", "\u27e8", "\u2983", "@["];

    /// <summary>The brackets that close them.</summary>
    private static readonly string[] CLOSINGS = [")", "]", "}", "\u27e9", "\u2984"];

    /// <summary>
    /// The words that declare a local name with a value behind <c>:=</c>: Lean's terms
    /// <c>let</c>, <c>have</c>, <c>let_fun</c>, <c>let_delayed</c>, <c>let_tmp</c>, <c>haveI</c>
    /// and <c>letI</c> (<c>let rec</c> is a <c>let</c>), and the tactics <c>have'</c> and
    /// <c>let'</c> of the same shape.
    /// </summary>
    private static readonly FrozenSet<string> OWNERS = new[] { "let", "have", "let_fun", "let_delayed", "let_tmp", "haveI", "letI", "have'", "let'" }.ToFrozenSet(StringComparer.Ordinal);

    private const string CHALLENGE_EMPTY = "A challenge is one theorem that ends with `:= sorry` or `:= by sorry`. This text holds none.";
    private const string CHALLENGE_START = "A challenge starts with `theorem`, with at most a documentation comment before it: no modifier, no attribute, no `open`, `namespace`, `section`, `variable` or `universe`. An item's namespaces go into its field `open`.";
    private const string CHALLENGE_NAME = "The theorem of a challenge has a name of plain parts, written as it is and not from the root.";
    private const string CHALLENGE_SECOND = "A challenge is exactly one theorem. This starts a second command.";
    private const string CHALLENGE_END = "A challenge's statement ends at its first `:=` outside brackets that no `let` or `have` of the statement owns, and only `sorry` or `by sorry` follows that sign: a challenge states, it does not prove.";
    private const string SOLUTION_EMPTY = "A solution is a proof body or one declaration. This text holds neither.";
    private const string SOLUTION_NAME = "A solution that is a declaration declares the challenge's theorem, under exactly its name.";
    private const string SOLUTION_DECLARATION = "A solution is one declaration, or one proof body. This starts another declaration.";
    private const string SOLUTION_COMMAND = "A solution is one declaration, or one proof body. This starts another command.";
    private const string SOLUTION_ATTRIBUTE = "A solution's declaration takes no attribute before `theorem` or `lemma`.";
    private const string SOLUTION_MODIFIER = "A solution's declaration takes no modifier before `theorem` or `lemma`.";
    private const string SOLUTION_PREFIX = "A solution's declaration takes no `... in` before `theorem` or `lemma`. Inside the proof it may stand.";

    #endregion

    #region Functions

    /// <summary>
    /// Holds a text to the shape of a challenge.
    /// </summary>
    /// <param name="text">The text as the lexer read it.</param>
    /// <param name="commands">Its commands.</param>
    /// <param name="name">The theorem's name, its parts joined with dots.</param>
    /// <param name="headLength">How much of the text is the theorem's head, its first <c>:=</c> outside brackets included.</param>
    /// <returns>The first place where the text is not of the shape; null when it is.</returns>
    public static ProofLangFault? Challenge(ProofLangText text, List<ProofLangCommand> commands, out string name, out int headLength)
    {
        name = "";
        headLength = 0;
        var count = text.Code.Length;
        var at = count > 0 && text.CodeToken(0).Kind == ProofLangTokenKind.DocComment ? 1 : 0;
        if (at >= count)
            return Whole(text, ProofRefusalCodes.CHALLENGE_INVALID, CHALLENGE_EMPTY);

        var head = text.CodeToken(at);
        if (!text.IsWord(head, ProofLangWords.THEOREM))
            return ProofLangRules.Fault(head, ProofRefusalCodes.CHALLENGE_INVALID, CHALLENGE_START);

        if (at + 1 >= count || text.CodeToken(at + 1).Kind != ProofLangTokenKind.Name)
            return ProofLangRules.Fault(head, ProofRefusalCodes.CHALLENGE_INVALID, CHALLENGE_NAME);

        // The name is written into the text an item becomes: it is held to what a name a caller hands in is held to.
        var parts = text.Parts(text.CodeToken(at + 1));
        name = string.Join(DOT, parts);
        if (!ProofLangNameRules.IsPlain(parts) || ProofLangNameRules.Check(name) != null)
            return ProofLangRules.Fault(text.CodeToken(at + 1), ProofRefusalCodes.CHALLENGE_INVALID, CHALLENGE_NAME);

        if (commands.Count > 1)
            return ProofLangRules.Fault(text.CodeToken(commands[1].Head), ProofRefusalCodes.CHALLENGE_INVALID, CHALLENGE_SECOND);

        // The end of a text that was not read to its end says nothing.
        if (text.Fault != null)
            return null;

        var place = Statement(text, at + 2, count, out var assign);
        if (place != NONE)
            return ProofLangRules.Fault(text.CodeToken(place), ProofRefusalCodes.CHALLENGE_INVALID, CHALLENGE_END);

        headLength = text.CodeToken(assign).End;
        return null;
    }

    /// <summary>
    /// Holds a text to the shape of a solution of a challenge.
    /// </summary>
    /// <param name="text">The text as the lexer read it.</param>
    /// <param name="commands">Its commands.</param>
    /// <param name="challenge">The challenge, as accepted.</param>
    /// <param name="isDeclaration">Whether the text is a whole declaration; false for a proof body.</param>
    /// <returns>The first place where the text is not of the shape; null when it is.</returns>
    public static ProofLangFault? Solution(ProofLangText text, List<ProofLangCommand> commands, ProofLangChallenge challenge, out bool isDeclaration)
    {
        isDeclaration = false;
        var count = text.Code.Length;
        if (count == 0)
            return Whole(text, ProofRefusalCodes.SYNTAX_ERROR, SOLUTION_EMPTY);

        var at = text.CodeToken(0).Kind == ProofLangTokenKind.DocComment ? 1 : 0;
        if (at < count && IsTheorem(text, text.CodeToken(at)))
        {
            isDeclaration = true;
            if (at + 1 >= count || text.CodeToken(at + 1).Kind != ProofLangTokenKind.Name)
                return ProofLangRules.Fault(text.CodeToken(at), ProofRefusalCodes.NAME_MISMATCH, SOLUTION_NAME);

            // Names are compared part by part: a part between guillemets is the part.
            if (!text.Parts(text.CodeToken(at + 1)).SequenceEqual(challenge.Name.Split(DOT)))
                return ProofLangRules.Fault(text.CodeToken(at + 1), ProofRefusalCodes.NAME_MISMATCH, SOLUTION_NAME);

            return commands.Count > 1 ? Another(text, commands[1]) : null;
        }

        if (commands.Count == 0)
            return null;

        // A declaration with something before its keyword is refused for that; any other command, for being one.
        var first = commands[0];
        return first.Start == 0 && IsTheorem(text, text.CodeToken(first.Head)) ? Before(text, first) : Another(text, first);
    }

    /// <summary>
    /// Holds the rest of a theorem behind its name to the shape of a statement. Walking the
    /// tokens that stand outside every bracket (a binder's default value, a field of a structure
    /// and a named argument stand inside one), every word of the <c>let</c> family
    /// (<see cref="OWNERS"/>) owns the next such <c>:=</c>; the head ends at the first <c>:=</c>
    /// that no such word owns, and behind it come exactly <c>sorry</c> or <c>by sorry</c>, and the
    /// end. So a <c>let</c> at the top level of a statement passes, and a proof that ends with the
    /// <c>sorry</c> of one of its steps does not: its first sign is owned by nothing, and a proof
    /// follows it.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="after">The first token behind the theorem's name.</param>
    /// <param name="end">The place behind the theorem's last token.</param>
    /// <param name="assign">The place of the sign that ends the head; -1 when there is none.</param>
    /// <returns>The place of the first token that breaks the shape (the last token when the theorem ends too early); -1 when the theorem is of the shape.</returns>
    public static int Statement(ProofLangText text, int after, int end, out int assign)
    {
        assign = NONE;
        var depth = 0;
        var owners = 0;
        var lookup = OWNERS.GetAlternateLookup<ReadOnlySpan<char>>();
        for (var at = after; at < end && assign == NONE; at++)
        {
            var token = text.CodeToken(at);
            if (token.Kind == ProofLangTokenKind.Name)
            {
                if (depth == 0 && text.IsWord(token) && lookup.Contains(text.Span(token)))
                    owners++;

                continue;
            }

            if (token.Kind != ProofLangTokenKind.Symbol)
                continue;

            if (IsIn(text, token, OPENINGS))
                depth++;
            else if (IsIn(text, token, CLOSINGS))
                depth = Math.Max(0, depth - 1);
            else if (depth == 0 && text.IsSymbol(token, ASSIGN) && owners > 0)
                owners--;
            else if (depth == 0 && text.IsSymbol(token, ASSIGN))
                assign = at;
        }

        if (assign == NONE)
            return end - 1;

        var next = assign + 1;
        if (next < end && text.IsWord(text.CodeToken(next), ProofLangWords.BY))
            next++;

        if (next >= end)
            return end - 1;

        if (!text.IsWord(text.CodeToken(next), ProofLangWords.SORRY))
            return next;

        return next + 1 < end ? next + 1 : NONE;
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

    private static bool IsTheorem(ProofLangText text, ProofLangToken token)
    {
        return text.IsWord(token, ProofLangWords.THEOREM) || text.IsWord(token, ProofLangWords.LEMMA);
    }

    /// <summary>A command a solution may not hold: a second declaration, or anything else.</summary>
    private static ProofLangFault Another(ProofLangText text, ProofLangCommand command)
    {
        var head = text.CodeToken(command.Head);
        return text.IsWord(head) && text.IsIn(head, ProofLangWords.DECLARATIONS)
            ? ProofLangRules.Fault(head, ProofRefusalCodes.DECLARATION_COUNT, SOLUTION_DECLARATION)
            : ProofLangRules.Fault(head, ProofRefusalCodes.COMMAND_NOT_ALLOWED, SOLUTION_COMMAND);
    }

    /// <summary>What stands before the keyword of a solution's declaration, the first of it in the text.</summary>
    private static ProofLangFault Before(ProofLangText text, ProofLangCommand command)
    {
        var first = int.MaxValue;
        var fault = default(ProofLangFault);
        foreach (var (place, code, reason) in new[]
                 {
                     (command.Attributes, ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED, SOLUTION_ATTRIBUTE),
                     (command.Modifier, ProofRefusalCodes.COMMAND_NOT_ALLOWED, SOLUTION_MODIFIER),
                     (command.Prefix, ProofRefusalCodes.COMMAND_NOT_ALLOWED, SOLUTION_PREFIX)
                 })
        {
            if (place == NONE || place >= first)
                continue;

            first = place;
            fault = ProofLangRules.Fault(text.CodeToken(place), code, reason);
        }

        // Nothing but documentation comments before the keyword, and more than one of them: no declaration Lean reads.
        return first == int.MaxValue ? Another(text, command) : fault;
    }

    /// <summary>A fault about the text as a whole; none when the text was not read to its end.</summary>
    private static ProofLangFault? Whole(ProofLangText text, string code, string reason)
    {
        return text.Fault == null ? new ProofLangFault(text.Text.Length, 0, 0, code, reason) : null;
    }

    #endregion
}
