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

    private const string CHALLENGE_EMPTY = "A challenge is one theorem that ends with `:= sorry` or `:= by sorry`. This text holds none.";
    private const string CHALLENGE_START = "A challenge starts with `theorem`, with at most a documentation comment before it: no modifier, no attribute, no `open`, `namespace`, `section`, `variable` or `universe`. An item's namespaces go into its field `open`.";
    private const string CHALLENGE_NAME = "The theorem of a challenge has a name of plain parts, written as it is and not from the root.";
    private const string CHALLENGE_SECOND = "A challenge is exactly one theorem. This starts a second command.";
    private const string CHALLENGE_END = "A challenge ends with `:= sorry` or `:= by sorry`: it states, it does not prove.";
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
    /// <param name="headLength">How much of the text is the theorem's head, its last <c>:=</c> included.</param>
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

        var assign = Assign(text, at + 1, count);
        if (assign == NONE)
            return ProofLangRules.Fault(text.CodeToken(count - 1), ProofRefusalCodes.CHALLENGE_INVALID, CHALLENGE_END);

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
    /// Where the <c>:=</c> stands that <c>sorry</c> or <c>by sorry</c> follows at the end of a stretch of tokens.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="after">The place the sign must stand behind.</param>
    /// <param name="end">The place behind the last token of the stretch.</param>
    /// <returns>The place of the sign among the tokens Lean's parser sees; -1 when the stretch does not end so.</returns>
    public static int Assign(ProofLangText text, int after, int end)
    {
        var last = end - 1;
        if (last <= after || !text.IsWord(text.CodeToken(last), ProofLangWords.SORRY))
            return NONE;

        var assign = last - 1;
        if (assign > after && text.IsWord(text.CodeToken(assign), ProofLangWords.BY))
            assign--;

        return assign > after && text.IsSymbol(text.CodeToken(assign), ASSIGN) ? assign : NONE;
    }

    #endregion

    #region Tools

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
