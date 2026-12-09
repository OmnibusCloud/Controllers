namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The shape of one module of a <c>replay</c> challenge: a project's own challenge file as the project wrote it, held to
/// the allow-list of <see cref="ProofLangModuleWords"/>.
/// <list type="bullet">
/// <item>At most one <c>module</c> as the very first word (comments aside): a file of Lean's module system.</item>
/// <item><c>import</c> lines before every other command, each of one module the caller allows; <c>public import</c>
/// in a file of the module system; never <c>import all</c> nor <c>meta import</c>.</item>
/// <item>Then only the commands of <see cref="ProofLangModuleWords.COMMANDS"/>, each with only the modifiers its kind
/// takes, the attributes of the allow-list (<see cref="ProofLangAttributeRules"/>), and as prefixes only
/// <c>open ... in</c>, <c>set_option ... in</c> and <c>variable ... in</c>.</item>
/// <item>A theorem's body is <c>sorry</c> or <c>by sorry</c>: a challenge states, it does not prove. Every other tactic
/// block is <c>by</c> and one tactic of a short list (<see cref="ProofLangTacticRules"/>).</item>
/// <item>A notation's atoms keep to the rule of an atom (<see cref="ProofLangNotationRules"/>).</item>
/// </list>
/// The rules follow the scopes the module opens and closes, and give every theorem its full name: the namespaces around
/// it, then its own parts, or its own parts alone behind <c>_root_</c>. A <c>private</c> theorem declares no name a
/// manifest can name.
/// </summary>
internal static class ProofLangModuleRules
{
    #region Constants

    private const string ATTRIBUTES_OPEN = "@[";
    private const string BRACKET_OPEN = "[";
    private const string BRACKET_CLOSE = "]";
    private const char LINE_FEED = '\n';
    private const char DOT = '.';
    private const int NONE = -1;

    private const string NOT_A_COMMAND = "A module of a challenge is a list of commands, after `module` in a file of Lean's module system. This text starts with something else.";
    private const string COMMAND = "A module of a challenge holds only `import`, `theorem ... := sorry`, `def`, `abbrev`, `instance`, `structure`, `class`, `inductive`, `open`, `namespace`, `section`, `end`, `variable`, `universe`, `export`, `attribute`, `set_option`, `notation` and `notation3`.";
    private const string PREFIX = "Only `open ... in`, `set_option ... in` and `variable ... in` stand before a command of a challenge's module.";
    private const string PREFIX_ALONE = "A `variable ... in` stands before the command it is for.";
    private const string MODIFIER = "This modifier does not stand here: a declaration takes `private`, `public`, `protected`, and `noncomputable` but a theorem; an instance or a notation `local` or `scoped`; a section `public` and `noncomputable`; an import `public` after `module`. Nothing takes `meta`.";
    private const string CLASS_ALONE = "A `class` is followed by its name, or by `inductive`.";
    private const string IMPORT_LATE = "An `import` stands before every other command.";
    private const string IMPORT_SHAPE = "An `import` names one module, and nothing else follows it.";
    private const string IMPORT_ALL = "`import all` reads what a module keeps private. A challenge imports what a module makes public.";
    private const string IMPORT_NOT_ALLOWED = "This module is not among the modules the challenge may import: the profile's own and the challenge's earlier modules.";
    private const string NAME_MISSING = "This command needs a name behind its keyword.";
    private const string THEOREM_END = "A theorem's statement ends at its first `:=` outside brackets that no `let` or `have` of the statement owns, and only `sorry` or `by sorry` follows that sign: a challenge states, it does not prove.";
    private const string END_MISMATCH = "This `end` closes nothing, or another name than the one that is open.";

    #endregion

    #region Functions

    /// <summary>
    /// Holds a text to the shape of a challenge's module.
    /// </summary>
    /// <param name="text">The text as the lexer read it.</param>
    /// <param name="commands">Its commands.</param>
    /// <param name="allowed">The modules the text may import.</param>
    /// <param name="reading">Takes what the text imports and declares, whether it is of the module system and defines notation, and its notations' atoms.</param>
    /// <returns>The first place where the text is not of the shape; null when it is.</returns>
    public static ProofLangFault? Check(ProofLangText text, List<ProofLangCommand> commands, HashSet<string> allowed, ProofLangModuleReading reading)
    {
        var count = text.Code.Length;
        if (count == 0)
            return null;

        var first = text.IsWord(text.CodeToken(0), ProofLangModuleWords.MODULE) ? 1 : 0;
        reading.IsModule = first == 1;
        var shape = first == count ? null : Commands(text, commands, first, allowed, reading);
        foreach (var other in new[] { ProofLangAttributeRules.First(text), ProofLangTacticRules.First(text, commands) })
        {
            if (other != null && (shape == null || other.Value.Order < shape.Value.Order))
                shape = other;
        }

        return shape;
    }

    #endregion

    #region Tools

    private static ProofLangFault? Commands(ProofLangText text, List<ProofLangCommand> commands, int first, HashSet<string> allowed, ProofLangModuleReading reading)
    {
        var count = text.Code.Length;
        if (commands.Count == 0 || commands[0].Start != first)
            return ProofLangRules.Fault(text.CodeToken(first), ProofRefusalCodes.SYNTAX_ERROR, NOT_A_COMMAND);

        var scopes = new List<(string Header, bool IsNamespace)>();
        var declared = false;
        for (var index = 0; index < commands.Count; index++)
        {
            var command = commands[index];
            var last = index + 1 == commands.Count;
            var end = last ? count : commands[index + 1].Start;
            var head = text.CodeToken(command.Head);

            // A word behind a hash sign is refused as a word, at this very place.
            if (head.Kind == ProofLangTokenKind.HashWord)
                continue;

            if (!text.IsWord(head) || !text.IsIn(head, ProofLangModuleWords.COMMANDS))
                return ProofLangRules.Fault(head, ProofRefusalCodes.COMMAND_NOT_ALLOWED, COMMAND);

            var isImport = text.IsWord(head, ProofLangWords.IMPORT);
            var fault = Before(text, command, reading.IsModule, out var isPrivate)
                        ?? Trailing(text, command, end, last)
                        ?? (isImport
                            ? Import(text, command, end, allowed, declared, reading.Imports)
                            : Declared(text, commands, index, end, complete: !last || text.Fault == null, isPrivate, scopes, reading));
            if (fault != null)
                return fault;

            declared |= !isImport;
        }

        return null;
    }

    /// <summary>
    /// What stands before a command's keyword: of the modifiers, only those its kind takes. Its documentation, its lists of
    /// attributes (held apart) and the prefixes <c>open ... in</c> and <c>set_option ... in</c> are passed over.
    /// </summary>
    private static ProofLangFault? Before(ProofLangText text, ProofLangCommand command, bool isModule, out bool isPrivate)
    {
        isPrivate = false;
        var head = text.CodeToken(command.Head);
        for (var at = command.Start; at < command.Head; at++)
        {
            var token = text.CodeToken(at);
            if (text.IsSymbol(token, ATTRIBUTES_OPEN))
            {
                at = Closing(text, at, command.Head);
                continue;
            }

            if (text.IsWord(token, ProofLangWords.OPEN) || text.IsWord(token, ProofLangWords.SET_OPTION))
            {
                at = PrefixEnd(text, at, command.Head);
                continue;
            }

            if (!text.IsWord(token) || !text.IsIn(token, ProofLangWords.MODIFIERS))
                continue;

            if (!Takes(text, head, token, isModule))
                return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, MODIFIER);

            isPrivate |= text.IsWord(token, ProofLangModuleWords.PRIVATE);
        }

        return null;
    }

    /// <summary>Whether a command of a kind takes a modifier.</summary>
    private static bool Takes(ProofLangText text, ProofLangToken head, ProofLangToken modifier, bool isModule)
    {
        if (text.IsWord(head, ProofLangWords.IMPORT))
            return isModule && text.IsWord(modifier, ProofLangModuleWords.PUBLIC);

        if (text.IsWord(head, ProofLangWords.SECTION))
            return text.IsIn(modifier, ProofLangModuleWords.SECTION_MODIFIERS);

        if (text.IsWord(head, ProofLangModuleWords.NOTATION) || text.IsWord(head, ProofLangModuleWords.NOTATION3))
            return text.IsIn(modifier, ProofLangModuleWords.SCOPE_MODIFIERS);

        if (!text.IsIn(head, ProofLangModuleWords.DECLARATIONS))
            return false;

        if (text.IsWord(head, ProofLangWords.THEOREM) && text.IsWord(modifier, ProofLangWords.NONCOMPUTABLE))
            return false;

        return text.IsIn(modifier, ProofLangModuleWords.DECLARATION_MODIFIERS) || (text.IsWord(head, "instance") && text.IsIn(modifier, ProofLangModuleWords.SCOPE_MODIFIERS));
    }

    /// <summary>
    /// A command whose last token is <c>in</c> is a prefix of the next one: only <c>variable</c> may be one here, and
    /// only before a command (<c>open ... in</c> and <c>set_option ... in</c> the splitter takes as prefixes already).
    /// </summary>
    private static ProofLangFault? Trailing(ProofLangText text, ProofLangCommand command, int end, bool last)
    {
        if (end - 1 <= command.Head || !text.IsWord(text.CodeToken(end - 1), ProofLangWords.IN))
            return null;

        var word = text.CodeToken(end - 1);
        if (!text.IsWord(text.CodeToken(command.Head), ProofLangModuleWords.VARIABLE))
            return ProofLangRules.Fault(word, ProofRefusalCodes.COMMAND_NOT_ALLOWED, PREFIX);

        return last ? ProofLangRules.Fault(word, ProofRefusalCodes.SYNTAX_ERROR, PREFIX_ALONE) : null;
    }

    private static ProofLangFault? Import(ProofLangText text, ProofLangCommand command, int end, HashSet<string> allowed, bool declared, List<string> imports)
    {
        var head = text.CodeToken(command.Head);
        if (declared)
            return ProofLangRules.Fault(head, ProofRefusalCodes.COMMAND_NOT_ALLOWED, IMPORT_LATE);

        var name = command.Head + 1;
        if (name >= end || text.CodeToken(name).Kind != ProofLangTokenKind.Name)
            return ProofLangRules.Fault(head, ProofRefusalCodes.SYNTAX_ERROR, IMPORT_SHAPE);

        // Lean reads `all` behind `import` as the word of `import all`, whatever follows it.
        if (text.IsWord(text.CodeToken(name), ProofLangModuleWords.ALL) && name + 1 < end)
            return ProofLangRules.Fault(text.CodeToken(name), ProofRefusalCodes.COMMAND_NOT_ALLOWED, IMPORT_ALL);

        var module = string.Join(DOT, text.Parts(text.CodeToken(name)));
        if (!allowed.Contains(module))
            return ProofLangRules.Fault(text.CodeToken(name), ProofRefusalCodes.COMMAND_NOT_ALLOWED, IMPORT_NOT_ALLOWED);

        if (name + 1 < end)
            return ProofLangRules.Fault(text.CodeToken(name + 1), ProofRefusalCodes.SYNTAX_ERROR, IMPORT_SHAPE);

        imports.Add(module);
        return null;
    }

    /// <summary>Holds a command that is no import to what a command of its kind may be.</summary>
    private static ProofLangFault? Declared(ProofLangText text, List<ProofLangCommand> commands, int index, int end, bool complete, bool isPrivate,
        List<(string Header, bool IsNamespace)> scopes, ProofLangModuleReading reading)
    {
        var command = commands[index];
        var head = text.CodeToken(command.Head);
        var isTheorem = text.IsWord(head, ProofLangWords.THEOREM);
        var isNamespace = text.IsWord(head, ProofLangWords.NAMESPACE);
        var isSection = text.IsWord(head, ProofLangWords.SECTION);
        var isEnd = text.IsWord(head, ProofLangWords.END);

        // `class inductive`: two keywords of the splitter, one command of Lean's.
        if (text.IsWord(head, ProofLangModuleWords.CLASS) && end == command.Head + 1
            && (index + 1 == commands.Count || commands[index + 1].Start != end || !text.IsWord(text.CodeToken(commands[index + 1].Head), ProofLangModuleWords.INDUCTIVE)))
            return ProofLangRules.Fault(head, ProofRefusalCodes.SYNTAX_ERROR, CLASS_ALONE);

        if (text.IsWord(head, ProofLangModuleWords.NOTATION) || text.IsWord(head, ProofLangModuleWords.NOTATION3))
        {
            reading.DefinesNotation = true;
            return ProofLangNotationRules.Check(text, command.Head, end, reading.Atoms);
        }

        if (!isTheorem && !isNamespace && !isSection && !isEnd)
            return null;

        var name = Name(text, command, end, anywhere: isTheorem);
        var fromRoot = name != null && name[0] == ProofLangWords.ROOT;
        if ((isTheorem || isNamespace) && (name == null || (fromRoot && (isNamespace || name.Count == 1))))
            return ProofLangRules.Fault(head, ProofRefusalCodes.SYNTAX_ERROR, NAME_MISSING);

        if (isEnd && !Close(scopes, name))
            return ProofLangRules.Fault(head, ProofRefusalCodes.SYNTAX_ERROR, END_MISMATCH);

        if (isTheorem)
        {
            if (complete && ProofLangItemRules.Statement(text, command.Head + 1, end, out _) is var place && place != NONE)
                return ProofLangRules.Fault(text.CodeToken(place), ProofRefusalCodes.CHALLENGE_INVALID, THEOREM_END);

            // A private theorem's name is one of the file's own: no manifest names it.
            if (!isPrivate)
                reading.Theorems.Add(ProofLangNameRules.Write(fromRoot ? name!.Skip(1) : scopes.Where(scope => scope.IsNamespace).Select(scope => scope.Header).Concat(name!)));
        }
        else if (isNamespace || isSection)
        {
            foreach (var part in name ?? [""])
                scopes.Add((part, isNamespace));
        }

        return null;
    }

    /// <summary>
    /// The name behind a command's keyword. As Lean does, it takes a name for the name of a
    /// scope only when the name stands further right than the command starts: a name at the
    /// start of the next line is no part of an <c>end</c> or a <c>section</c>. The name of a
    /// theorem is taken wherever it stands.
    /// </summary>
    private static List<string>? Name(ProofLangText text, ProofLangCommand command, int end, bool anywhere)
    {
        var at = command.Head + 1;
        if (at >= end || text.CodeToken(at).Kind != ProofLangTokenKind.Name)
            return null;

        // On the line the command starts on a name stands further right; only a name on a later line needs its column.
        var name = text.CodeToken(at);
        var start = text.CodeToken(command.Start);
        return anywhere || name.Line == start.Line || Column(text, name) > Column(text, start) ? text.Parts(name) : null;
    }

    private static int Column(ProofLangText text, ProofLangToken token)
    {
        return token.Offset - 1 - (token.Offset == 0 ? NONE : text.Text.LastIndexOf(LINE_FEED, token.Offset - 1));
    }

    /// <summary>
    /// Closes the innermost scopes with an <c>end</c>: one scope for every part of its name,
    /// each under exactly that part; an <c>end</c> without a name closes one section without a name.
    /// </summary>
    private static bool Close(List<(string Header, bool IsNamespace)> scopes, List<string>? name)
    {
        var parts = name ?? [""];
        if (parts.Count > scopes.Count)
            return false;

        var first = scopes.Count - parts.Count;
        for (var index = 0; index < parts.Count; index++)
        {
            if (scopes[first + index].Header != parts[index])
                return false;
        }

        scopes.RemoveRange(first, parts.Count);
        return true;
    }

    /// <summary>The bracket that closes a list of attributes opened at a place, before a bound; the place before the bound when none does.</summary>
    private static int Closing(ProofLangText text, int open, int bound)
    {
        var depth = 0;
        for (var at = open; at < bound; at++)
        {
            var token = text.CodeToken(at);
            if (text.IsSymbol(token, ATTRIBUTES_OPEN) || text.IsSymbol(token, BRACKET_OPEN))
                depth++;
            else if (text.IsSymbol(token, BRACKET_CLOSE) && --depth == 0)
                return at;
        }

        return bound - 1;
    }

    /// <summary>The <c>in</c> of a prefix that starts at a place, before a bound; the place before the bound when there is none.</summary>
    private static int PrefixEnd(ProofLangText text, int word, int bound)
    {
        for (var at = word + 1; at < bound; at++)
        {
            if (text.IsWord(text.CodeToken(at), ProofLangWords.IN))
                return at;
        }

        return bound - 1;
    }

    #endregion
}
