namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// Cuts a Lean text into commands. A command starts at every command keyword that stands
/// outside a comment and a string, whatever brackets are open around it: after a syntax error
/// Lean skips to the next command keyword and goes on from there, so a keyword behind an
/// unclosed bracket still starts a command. Terms are not parsed.
/// <para>
/// Two keywords are also prefixes of a term, a tactic block or a command: <c>open ... in</c> and
/// <c>set_option ... in</c>. Such a word starts no command when an <c>in</c> follows it before
/// the next command keyword.
/// </para>
/// </summary>
internal static class ProofLangSplitter
{
    #region Constants

    private const string ATTRIBUTES_OPEN = "@[";
    private const string BRACKET_OPEN = "[";
    private const string BRACKET_CLOSE = "]";
    private const int NONE = -1;

    #endregion

    #region Functions

    /// <summary>
    /// Cuts a text into its commands.
    /// </summary>
    /// <param name="text">The text as the lexer read it.</param>
    /// <returns>The commands in order. What stands before the first one, and is no part of it, belongs to no command.</returns>
    public static List<ProofLangCommand> Split(ProofLangText text)
    {
        var tokens = text.Tokens;
        var code = text.Code;
        var commands = new List<ProofLangCommand>();
        var prefixes = new Dictionary<int, int>();
        var lastHead = NONE;

        for (var at = 0; at < code.Length; at++)
        {
            var token = tokens[code[at]];
            if (token.Kind != ProofLangTokenKind.HashWord)
            {
                if (!text.IsWord(token) || !text.IsIn(token, ProofLangWords.COMMANDS))
                    continue;

                if (text.IsWord(token, ProofLangWords.OPEN) || text.IsWord(token, ProofLangWords.SET_OPTION))
                {
                    var end = PrefixEnd(text, at);
                    if (end != NONE)
                    {
                        // No command keyword stands between the word and its `in`: nothing is passed over.
                        prefixes[end] = at;
                        at = end;
                        continue;
                    }
                }
            }

            commands.Add(Command(text, at, lastHead, prefixes));
            lastHead = at;
        }

        return commands;
    }

    #endregion

    #region Tools

    /// <summary>The <c>in</c> that makes a word a prefix: the first one before the next command keyword.</summary>
    private static int PrefixEnd(ProofLangText text, int at)
    {
        var tokens = text.Tokens;
        var code = text.Code;
        for (var next = at + 1; next < code.Length; next++)
        {
            var token = tokens[code[next]];
            if (token.Kind == ProofLangTokenKind.HashWord)
                return NONE;

            if (!text.IsWord(token))
                continue;

            if (text.IsWord(token, ProofLangWords.IN))
                return next;

            if (text.IsIn(token, ProofLangWords.COMMANDS))
                return NONE;
        }

        return NONE;
    }

    /// <summary>
    /// The command whose keyword stands at a place, with what stood before the keyword: going
    /// back from it over modifiers, lists of attributes, prefixes and a documentation comment,
    /// and never past the keyword of the command before.
    /// </summary>
    private static ProofLangCommand Command(ProofLangText text, int head, int lastHead, Dictionary<int, int> prefixes)
    {
        var tokens = text.Tokens;
        var code = text.Code;
        var start = head;
        var doc = NONE;
        var attributes = NONE;
        var modifier = NONE;
        var prefix = NONE;

        var back = head - 1;
        while (back > lastHead)
        {
            var token = tokens[code[back]];
            if (token.Kind == ProofLangTokenKind.DocComment)
            {
                doc = back;
            }
            else if (text.IsWord(token) && text.IsIn(token, ProofLangWords.MODIFIERS))
            {
                modifier = back;
            }
            else if (text.IsWord(token, ProofLangWords.IN) && prefixes.TryGetValue(back, out var owner))
            {
                prefix = owner;
                back = owner;
            }
            else if (text.IsSymbol(token, BRACKET_CLOSE) && AttributesOpen(text, back, lastHead) is var open && open != NONE)
            {
                attributes = open;
                back = open;
            }
            else
            {
                break;
            }

            start = back;
            back--;
        }

        return new ProofLangCommand(head, start, doc, attributes, modifier, prefix);
    }

    /// <summary>The opening of the list of attributes that a bracket closes; none when the bracket closes something else.</summary>
    private static int AttributesOpen(ProofLangText text, int close, int lastHead)
    {
        var tokens = text.Tokens;
        var code = text.Code;
        var depth = 0;
        for (var back = close; back > lastHead; back--)
        {
            var token = tokens[code[back]];
            if (token.Kind != ProofLangTokenKind.Symbol)
                continue;

            if (text.IsSymbol(token, BRACKET_CLOSE))
            {
                depth++;
            }
            else if (text.IsSymbol(token, BRACKET_OPEN) || text.IsSymbol(token, ATTRIBUTES_OPEN))
            {
                if (--depth == 0)
                    return text.IsSymbol(token, ATTRIBUTES_OPEN) ? back : NONE;
            }
        }

        return NONE;
    }

    #endregion
}
