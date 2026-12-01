namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The shape of one module of a <c>replay</c> challenge. It holds only: <c>import</c> lines
/// first, each of a module the caller allows; then <c>theorem ... := sorry</c> (or
/// <c>:= by sorry</c>), plain <c>def</c> and <c>noncomputable def</c>, <c>open</c>,
/// <c>namespace</c>, <c>section</c>, <c>end</c>, <c>variable</c>, <c>universe</c>. No attribute and
/// no other modifier stands before a command, and no <c>... in</c>.
/// <para>
/// The rules follow the scopes the module opens and closes, and give every theorem its full
/// name: the namespaces around it, then its own parts, or its own parts alone behind
/// <c>_root_</c>.
/// </para>
/// </summary>
internal static class ProofLangModuleRules
{
    #region Constants

    private const string ATTRIBUTES_OPEN = "@[";
    private const string VARIABLE = "variable";
    private const string UNIVERSE = "universe";
    private const char LINE_FEED = '\n';
    private const char DOT = '.';
    private const int NONE = -1;

    private const string NOT_A_COMMAND = "A module of a challenge is a list of commands. This text starts with something else.";
    private const string COMMAND = "A module of a challenge holds only `import`, `theorem ... := sorry`, `def`, `noncomputable def`, `open`, `namespace`, `section`, `end`, `variable` and `universe`.";
    private const string PREFIX = "No `... in` stands before a command of a challenge's module.";
    private const string ATTRIBUTE = "No attribute stands before a command of a challenge's module.";
    private const string MODIFIER = "No modifier stands before a command of a challenge's module, but `noncomputable` before `def`.";
    private const string IMPORT_LATE = "An `import` stands before every other command.";
    private const string IMPORT_SHAPE = "An `import` names one module, and nothing else follows it.";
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
    /// <param name="imports">Takes the modules the text imports, in its order.</param>
    /// <param name="theorems">Takes the full names of the theorems the text declares, in its order.</param>
    /// <returns>The first place where the text is not of the shape; null when it is.</returns>
    public static ProofLangFault? Check(ProofLangText text, List<ProofLangCommand> commands, HashSet<string> allowed, List<string> imports, List<string> theorems)
    {
        var count = text.Code.Length;
        if (count == 0)
            return null;

        if (commands.Count == 0 || commands[0].Start != 0)
            return ProofLangRules.Fault(text.CodeToken(0), ProofRefusalCodes.SYNTAX_ERROR, NOT_A_COMMAND);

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

            var isImport = text.IsWord(head, ProofLangWords.IMPORT);
            var fault = Before(text, command)
                        ?? (isImport
                            ? Import(text, command, end, allowed, declared, imports)
                            : Declared(text, command, end, complete: !last || text.Fault == null, scopes, theorems));
            if (fault != null)
                return fault;

            declared |= !isImport;
        }

        return null;
    }

    #endregion

    #region Tools

    /// <summary>What stands before a command's keyword and may not: a prefix, an attribute, a modifier other than <c>noncomputable</c> before <c>def</c>.</summary>
    private static ProofLangFault? Before(ProofLangText text, ProofLangCommand command)
    {
        if (command.Prefix != NONE)
            return ProofLangRules.Fault(text.CodeToken(command.Prefix), ProofRefusalCodes.COMMAND_NOT_ALLOWED, PREFIX);

        var isDef = text.IsWord(text.CodeToken(command.Head), ProofLangWords.DEF);
        for (var at = command.Start; at < command.Head; at++)
        {
            var token = text.CodeToken(at);
            if (text.IsSymbol(token, ATTRIBUTES_OPEN))
                return ProofLangRules.Fault(token, ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED, ATTRIBUTE);

            if (text.IsWord(token) && text.IsIn(token, ProofLangWords.MODIFIERS) && !(isDef && text.IsWord(token, ProofLangWords.NONCOMPUTABLE)))
                return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, MODIFIER);
        }

        return null;
    }

    private static ProofLangFault? Import(ProofLangText text, ProofLangCommand command, int end, HashSet<string> allowed, bool declared, List<string> imports)
    {
        var head = text.CodeToken(command.Head);
        if (declared)
            return ProofLangRules.Fault(head, ProofRefusalCodes.COMMAND_NOT_ALLOWED, IMPORT_LATE);

        var name = command.Head + 1;
        if (name >= end || text.CodeToken(name).Kind != ProofLangTokenKind.Name)
            return ProofLangRules.Fault(head, ProofRefusalCodes.SYNTAX_ERROR, IMPORT_SHAPE);

        var module = string.Join(DOT, text.Parts(text.CodeToken(name)));
        if (!allowed.Contains(module))
            return ProofLangRules.Fault(text.CodeToken(name), ProofRefusalCodes.COMMAND_NOT_ALLOWED, IMPORT_NOT_ALLOWED);

        if (name + 1 < end)
            return ProofLangRules.Fault(text.CodeToken(name + 1), ProofRefusalCodes.SYNTAX_ERROR, IMPORT_SHAPE);

        imports.Add(module);
        return null;
    }

    /// <summary>Holds a command that is no import to the list of the commands a module may hold.</summary>
    private static ProofLangFault? Declared(ProofLangText text, ProofLangCommand command, int end, bool complete, List<(string Header, bool IsNamespace)> scopes, List<string> theorems)
    {
        var head = text.CodeToken(command.Head);
        var isTheorem = text.IsWord(head, ProofLangWords.THEOREM);
        var isNamespace = text.IsWord(head, ProofLangWords.NAMESPACE);
        var isSection = text.IsWord(head, ProofLangWords.SECTION);
        var isEnd = text.IsWord(head, ProofLangWords.END);
        if (!isTheorem && !isNamespace && !isSection && !isEnd && !text.IsWord(head, ProofLangWords.DEF) && !text.IsWord(head, ProofLangWords.OPEN)
            && !text.IsWord(head, VARIABLE) && !text.IsWord(head, UNIVERSE))
            return ProofLangRules.Fault(head, ProofRefusalCodes.COMMAND_NOT_ALLOWED, COMMAND);

        var name = Name(text, command, end, anywhere: isTheorem);
        var fromRoot = name != null && name[0] == ProofLangWords.ROOT;
        if ((isTheorem || isNamespace) && (name == null || (fromRoot && (isNamespace || name.Count == 1))))
            return ProofLangRules.Fault(head, ProofRefusalCodes.SYNTAX_ERROR, NAME_MISSING);

        if (isEnd && !Close(scopes, name))
            return ProofLangRules.Fault(head, ProofRefusalCodes.SYNTAX_ERROR, END_MISMATCH);

        // An attribute inside a command (on a definition behind `where`) is one no less.
        for (var at = command.Head + 1; at < end; at++)
        {
            if (text.IsSymbol(text.CodeToken(at), ATTRIBUTES_OPEN))
                return ProofLangRules.Fault(text.CodeToken(at), ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED, ATTRIBUTE);
        }

        if (isTheorem)
        {
            if (complete && ProofLangItemRules.Statement(text, command.Head + 1, end, out _) is var place && place != NONE)
                return ProofLangRules.Fault(text.CodeToken(place), ProofRefusalCodes.CHALLENGE_INVALID, THEOREM_END);

            theorems.Add(ProofLangNameRules.Write(fromRoot ? name!.Skip(1) : scopes.Where(scope => scope.IsNamespace).Select(scope => scope.Header).Concat(name!)));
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

    #endregion
}
