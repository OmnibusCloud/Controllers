namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The rules every Lean text is held to, whatever kind of text it is: the words it is refused
/// for, the attributes and the options it may not use, and the stretches Lean may read otherwise
/// than the lexer did.
/// <para>
/// A word is refused by its spelling wherever it stands outside a comment and a string, at any
/// depth of brackets, also inside a proof. After a syntax error Lean skips to the next command
/// keyword and goes on executing: a forbidden command behind an unclosed bracket is still run,
/// so no bracket makes a word harmless.
/// </para>
/// </summary>
internal static class ProofLangRules
{
    #region Constants

    private const string ATTRIBUTES_OPEN = "@[";
    private const string BRACKET_OPEN = "[";
    private const string BRACKET_CLOSE = "]";
    private const char DOT = '.';

    private const string HASH_COMMAND = "A word behind a hash sign is a command that runs while Lean reads the text. A text holds none.";
    private const string WORD_REFUSED = "This word runs code while Lean reads the text, changes what later text means, or brings in what the text was not given. It is refused wherever it stands outside a comment and a string.";
    private const string ATTRIBUTE_REFUSED = "This attribute puts compiled code in place of a definition. It is refused in every list of attributes.";
    private const string OPTION_REFUSED = "This option lifts a limit of the check or changes how Lean checks. A text may not set it.";
    private const string STRING_BRACE = "A string holds a brace. Lean reads what follows a brace as code when the string is interpolated, and reads on as code when that code does not parse; the text alone does not say which. Write the string without a brace.";
    private const string COMMENT_GLUED = "A comment stands directly behind a symbol. Lean reads it as a comment only when no notation takes its first character for its own. Put a blank before the comment.";
    private const int COMMENT_SHOWN = 2;
    private const string APOSTROPHE_UNSURE = "An apostrophe directly behind a symbol is part of a notation or starts a character literal, by what the file imports. Put a blank before it.";

    #endregion

    #region Functions

    /// <summary>
    /// The first place where a text breaks one of the rules.
    /// </summary>
    /// <param name="text">The text as the lexer read it.</param>
    /// <param name="imports">Whether the text may hold <c>import</c> (a module of a challenge may, as a command of its own).</param>
    /// <returns>The place and the rule; null when the text breaks none.</returns>
    public static ProofLangFault? First(ProofLangText text, bool imports)
    {
        var tokens = text.Tokens;
        var code = text.Code;
        var attributes = 0;
        var unsure = Unsure(text);

        for (var at = 0; at < code.Length; at++)
        {
            var token = tokens[code[at]];
            if (unsure != null && token.Offset >= unsure.Value.Offset)
                return unsure;

            if (token.Kind == ProofLangTokenKind.HashWord)
                return Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, HASH_COMMAND);

            if (token.Kind == ProofLangTokenKind.Symbol)
            {
                attributes = Depth(text, at, attributes);
                continue;
            }

            if (!text.IsWord(token))
                continue;

            if (attributes > 0 && text.IsIn(token, ProofLangWords.REFUSED_ATTRIBUTES))
                return Fault(token, ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED, ATTRIBUTE_REFUSED);

            if (text.IsIn(token, ProofLangWords.REFUSED, out var length) && !(imports && text.IsWord(token, ProofLangWords.IMPORT)))
                return new ProofLangFault(token.Offset, length, token.Line, ProofRefusalCodes.COMMAND_NOT_ALLOWED, WORD_REFUSED);

            if (text.IsWord(token, ProofLangWords.SET_OPTION) && at + 1 < code.Length && IsRefusedOption(text, tokens[code[at + 1]]))
                return Fault(tokens[code[at + 1]], ProofRefusalCodes.OPTION_NOT_ALLOWED, OPTION_REFUSED) with { Place = token.Offset };
        }

        return unsure;
    }

    /// <summary>A fault about one token.</summary>
    /// <param name="token">The token.</param>
    /// <param name="code">The rule's code.</param>
    /// <param name="reason">What is wrong, in a sentence.</param>
    /// <returns>The fault.</returns>
    public static ProofLangFault Fault(ProofLangToken token, string code, string reason)
    {
        return new ProofLangFault(token.Offset, token.Length, token.Line, code, reason);
    }

    #endregion

    #region Tools

    /// <summary>The first stretch the lexer is not sure of: a comment among them, which no rule of words looks at.</summary>
    private static ProofLangFault? Unsure(ProofLangText text)
    {
        foreach (var token in text.Tokens)
        {
            if (!token.Unsure)
                continue;

            var reason = token.Kind switch
            {
                ProofLangTokenKind.String or ProofLangTokenKind.StringPiece => STRING_BRACE,
                ProofLangTokenKind.Symbol or ProofLangTokenKind.Character => APOSTROPHE_UNSURE,
                _ => COMMENT_GLUED
            };
            return new ProofLangFault(token.Offset, token.IsSkipped || token.Kind == ProofLangTokenKind.DocComment ? Math.Min(token.Length, COMMENT_SHOWN) : token.Length, token.Line, ProofRefusalCodes.SYNTAX_ERROR, reason);
        }

        return null;
    }

    /// <summary>
    /// How deep the reading is in a list of attributes behind a symbol: a list opens at
    /// <c>@[</c> and at the bracket behind <c>attribute</c>, and closes with its bracket. A list
    /// that is never closed reaches to the end of the text.
    /// </summary>
    private static int Depth(ProofLangText text, int at, int depth)
    {
        var tokens = text.Tokens;
        var code = text.Code;
        var token = tokens[code[at]];

        if (text.IsSymbol(token, ATTRIBUTES_OPEN))
            return depth + 1;

        if (text.IsSymbol(token, BRACKET_OPEN))
            return depth > 0 || (at > 0 && text.IsWord(tokens[code[at - 1]], ProofLangWords.ATTRIBUTE)) ? depth + 1 : 0;

        return text.IsSymbol(token, BRACKET_CLOSE) && depth > 0 ? depth - 1 : depth;
    }

    /// <summary>
    /// Whether a name is an option a text may not set. Names are compared by their parts: a
    /// part between guillemets is the part.
    /// </summary>
    private static bool IsRefusedOption(ProofLangText text, ProofLangToken name)
    {
        if (name.Kind != ProofLangTokenKind.Name)
            return false;

        var parts = text.Parts(name);
        return parts[0] == ProofLangWords.REFUSED_OPTION_FAMILY || ProofLangWords.REFUSED_OPTIONS.Contains(string.Join(DOT, parts));
    }

    #endregion
}
