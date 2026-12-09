namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The rules every Lean text is held to, whatever kind of text it is: the words it is refused
/// for, the attributes and the options it may not use, the parameters through which a tactic
/// would take code of the text (<see cref="ProofLangTacticParameters"/>), and the stretches Lean
/// may read otherwise than the lexer did.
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

    private const string HASH_COMMAND = "This is a command of a hash sign, which runs while Lean reads the text. A text holds none.";
    private const string WORD_REFUSED = "This word runs code while Lean reads the text, changes what later text means, or brings in what the text was not given. It is refused wherever it stands outside a comment and a string.";
    private const string ATTRIBUTE_REFUSED = "This attribute puts compiled code in place of a definition, or runs a definition when a module is loaded. It is refused in every list of attributes.";
    private const string ATTRIBUTE_TACTIC = "In a list of attributes, `tactic` is Aesop's rule builder that runs a definition as a tactic, or the attribute that makes a definition a tactic's elaborator: either has Lean run the text's code. It is refused in every list of attributes.";
    private const string RUNNER_NAMESPACE = "This namespace holds scoped syntax that runs code written in the text (Qq's `by_elabq` and `run_tacq`). A module of a challenge may not open it.";
    private const string READER_NAMESPACE = "This namespace holds scoped syntax that reads text by rules of its own, which this check cannot follow. A text may not open it.";

    /// <summary>The words that stand among the names of an <c>open</c>.</summary>
    private static readonly string[] OPEN_WORDS = ["scoped", "hiding", "renaming"];

    /// <summary>The symbols that stand among the names of an <c>open</c>: the parentheses of names, the arrow of a renaming, a comma.</summary>
    private static readonly string[] OPEN_SYMBOLS = ["(", ")", "\u2192", ","];

    private const string OPTION_REFUSED ="A text may set only the options of a short list, which change how a proof is looked for or what is warned about. This option is not on it.";
    private const string OPTION_REFUSED_MODULE = "A module of a challenge may set only the options every text may set, a linter switched off (false; never linter.all), and the options a challenge is elaborated with to a value of their kind under the option's ceiling. This option or its value is not of them.";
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
    /// <param name="module">
    /// Whether the text is a module of a <c>replay</c> challenge: it may hold <c>import</c>, <c>notation</c> and
    /// <c>notation3</c> as commands of their own (the module's rules hold them), and set the options of a module
    /// (<see cref="ProofLangModuleOptions"/>), holds none of the tokens of <see cref="ProofLangModuleTokens"/> and opens no namespace of <see cref="ProofLangScopedRunners"/>;
    /// every other text, the options every text may set.
    /// </param>
    /// <param name="atoms">Where the strings start that are atoms of a notation's head, which the module's rules held: text, whatever they hold. Null: none.</param>
    /// <returns>The place and the rule; null when the text breaks none.</returns>
    public static ProofLangFault? First(ProofLangText text, bool module, IReadOnlySet<int>? atoms = null)
    {
        var tokens = text.Tokens;
        var code = text.Code;
        var attributes = 0;

        // What the lexer is not sure of, and a tactic's parameter that takes code: each stands where its token does.
        var pending = Earlier(Unsure(text, atoms), ProofLangTacticParameters.First(text));

        for (var at = 0; at < code.Length; at++)
        {
            var token = tokens[code[at]];
            if (pending != null && token.Offset >= pending.Value.Offset)
                return pending;

            if (token.Kind == ProofLangTokenKind.HashWord)
                return Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, HASH_COMMAND);

            // A module of a challenge holds no native evaluation, interpolated string or antiquotation.
            if (module && ProofLangModuleTokens.Fault(text, at) is { } own)
                return own;

            if (token.Kind == ProofLangTokenKind.Symbol)
            {
                attributes = Depth(text, at, attributes);
                continue;
            }

            if (!text.IsWord(token))
                continue;

            if (attributes > 0 && text.IsIn(token, ProofLangWords.REFUSED_ATTRIBUTES))
                return Fault(token, ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED, ATTRIBUTE_REFUSED);

            if (attributes > 0 && text.IsWord(token, ProofLangTacticParameters.TACTIC_BUILDER))
                return Fault(token, ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED, ATTRIBUTE_TACTIC);

            if (text.IsIn(token, ProofLangWords.REFUSED, out var length) && !(module && IsModuleCommand(text, token)))
                return new ProofLangFault(token.Offset, length, token.Line, ProofRefusalCodes.COMMAND_NOT_ALLOWED, WORD_REFUSED);

            if (text.IsWord(token, ProofLangWords.SET_OPTION) && Option(text, at, module) is { } option)
                return option;

            // The fault stands at a name behind the word: what the lexer is not sure of before it comes first.
            if ((text.IsWord(token, ProofLangWords.OPEN) || text.IsWord(token, ProofLangWords.NAMESPACE)) && Opened(text, at, module) is { } opened)
                return Earlier(pending, opened);
        }

        return pending;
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

    /// <summary>Of two faults, the one that stands first in the text; null when neither is.</summary>
    private static ProofLangFault? Earlier(ProofLangFault? first, ProofLangFault? second)
    {
        if (first == null)
            return second;

        return second != null && second.Value.Offset < first.Value.Offset ? second : first;
    }

    /// <summary>The first stretch the lexer is not sure of, an atom of a notation's head aside: a comment among them, which no rule of words looks at.</summary>
    private static ProofLangFault? Unsure(ProofLangText text, IReadOnlySet<int>? atoms)
    {
        foreach (var token in text.Tokens)
        {
            if (!token.Unsure || (atoms != null && token.Kind == ProofLangTokenKind.String && atoms.Contains(token.Offset)))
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
    /// The fault of a <c>set_option</c>, when the option it sets is not on the list a text may
    /// set: about the option's name, ordered where the word stands; or about the word itself
    /// when no name follows it. A name is on the list only as the list writes it: a part
    /// between guillemets, which Lean reads as the same name, is refused, so that one spelling
    /// of an option is the one that passes.
    /// </summary>
    private static ProofLangFault? Option(ProofLangText text, int at, bool module)
    {
        var word = text.CodeToken(at);
        if (at + 1 >= text.Code.Length || text.CodeToken(at + 1) is not { Kind: ProofLangTokenKind.Name } name)
            return Fault(word, ProofRefusalCodes.OPTION_NOT_ALLOWED, module ? OPTION_REFUSED_MODULE : OPTION_REFUSED);

        if (module)
            return ProofLangModuleOptions.IsAllowed(text, at + 1) ? null : Fault(name, ProofRefusalCodes.OPTION_NOT_ALLOWED, OPTION_REFUSED_MODULE) with { Place = word.Offset };

        var lookup = ProofLangOptions.ALLOWED.GetAlternateLookup<ReadOnlySpan<char>>();
        return lookup.Contains(text.Span(name)) ? null : Fault(name, ProofRefusalCodes.OPTION_NOT_ALLOWED, OPTION_REFUSED) with { Place = word.Offset };
    }

    /// <summary>Whether a refused word is one a module of a challenge holds as a command of its own, which the module's rules hold: <c>import</c>, <c>notation</c>, <c>notation3</c>.</summary>
    private static bool IsModuleCommand(ProofLangText text, ProofLangToken token)
    {
        return text.IsWord(token, ProofLangWords.IMPORT) || text.IsWord(token, ProofLangModuleWords.NOTATION) || text.IsWord(token, ProofLangModuleWords.NOTATION3);
    }

    /// <summary>
    /// The fault of an <c>open</c> or a <c>namespace</c> that opens a namespace whose scoped
    /// syntax reads text by rules of its own (in a module, also one whose scoped syntax runs the
    /// text's code): about the first such name behind the word. The names of an <c>open</c> run
    /// to its <c>in</c>, to the next command keyword or refused word, or to a token that is no
    /// name, no parenthesis, no arrow and no comma; a <c>namespace</c> has one name, and enters
    /// every namespace its leading parts make.
    /// </summary>
    private static ProofLangFault? Opened(ProofLangText text, int at, bool module)
    {
        var isNamespace = text.IsWord(text.CodeToken(at), ProofLangWords.NAMESPACE);
        for (var next = at + 1; next < text.Code.Length; next++)
        {
            var token = text.CodeToken(next);
            if (token.Kind != ProofLangTokenKind.Name)
            {
                if (!IsIn(text, token, OPEN_SYMBOLS))
                    return null;

                continue;
            }

            var word = text.IsWord(token);
            if (word && (text.IsWord(token, ProofLangWords.IN) || text.IsIn(token, ProofLangWords.COMMANDS) || text.IsIn(token, ProofLangWords.REFUSED)))
                return null;

            if (word && IsIn(text, token, OPEN_WORDS))
                continue;

            var parts = text.Parts(token);
            if (Enters(parts, isNamespace, ProofLangScopedReaders.IsReader))
                return Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, READER_NAMESPACE);

            if (module && Enters(parts, isNamespace, ProofLangScopedRunners.IsRunner))
                return Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, RUNNER_NAMESPACE);

            if (isNamespace)
                return null;
        }

        return null;
    }

    /// <summary>
    /// Whether a name that is opened, or made the scope, can be one of a table's namespaces. <c>open A.B</c> opens
    /// <c>A.B</c> alone; <c>namespace A.B</c> enters <c>A</c> and then <c>A.B</c>, and turns on the scoped syntax of
    /// each, so for a namespace every name its leading parts make is held to the table.
    /// </summary>
    private static bool Enters(List<string> parts, bool isNamespace, Func<IReadOnlyList<string>, bool> isIn)
    {
        if (!isNamespace)
            return isIn(parts);

        for (var count = parts.Count; count > 0; count--)
        {
            if (isIn(parts.GetRange(0, count)))
                return true;
        }

        return false;
    }

    /// <summary>Whether a token is spelled as one of a few spellings.</summary>
    private static bool IsIn(ProofLangText text, ProofLangToken token, string[] spellings)
    {
        var span = text.Span(token);
        foreach (var spelling in spellings)
        {
            if (span.SequenceEqual(spelling))
                return true;
        }

        return false;
    }

    #endregion
}
