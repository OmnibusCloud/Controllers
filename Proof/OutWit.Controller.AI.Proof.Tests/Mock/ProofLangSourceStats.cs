using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// What a reading of many Lean files comes to: how many files and bytes, what the lexer could
/// not read or was not sure of, the commands by their keyword, and the words at the start of a
/// line that the splitter took for no command: among them stand the command keywords its table
/// does not hold yet.
/// </summary>
internal sealed class ProofLangSourceStats
{
    #region Constants

    private const int MOST_KEPT_OF_A_KIND = 6;
    private const int SNIPPET_CHARACTERS = 120;
    private const char LINE_FEED = '\n';
    private const string HASH = "#";

    #endregion

    #region Functions

    /// <summary>Reads one file into the counts.</summary>
    /// <param name="name">The file's path, as a message names it.</param>
    /// <param name="bytes">The file.</param>
    public void Add(string name, byte[] bytes)
    {
        Files++;
        Bytes += bytes.Length;
        if (ProofLangCharacters.FirstInvalid(bytes, out _) >= 0)
            NotUtf8.Add(name);

        var text = System.Text.Encoding.UTF8.GetString(bytes);
        CountCharacters(text);

        var read = ProofLangLexer.Read(text);
        Tokens += read.Tokens.Count;
        if (read.Fault is { } fault)
        {
            Faults++;
            Keep(FaultsKept, fault.Reason, $"{name}:{fault.Line}: [{read.Shown(fault.Offset, fault.Length)}] in: {Snippet(text, fault.Offset)}");
        }
        else if (!ArePieces(read))
        {
            NotPieces.Add(name);
        }

        CountTokens(read, name);
        CountCommands(read);
    }

    #endregion

    #region Tools

    /// <summary>Whether the tokens stand one behind the other and end where the text ends.</summary>
    private static bool ArePieces(ProofLangText read)
    {
        var place = 0;
        foreach (var token in read.Tokens)
        {
            if (token.Offset != place || token.Length <= 0)
                return false;

            place = token.End;
        }

        return place == read.Text.Length;
    }

    private void CountCharacters(string text)
    {
        var found = false;
        for (var index = 0; index < text.Length; index++)
        {
            var unit = text[index];
            if (unit is >= ' ' and < (char)0x7F || unit == LINE_FEED || (unit == '\r' && index + 1 < text.Length && text[index + 1] == LINE_FEED))
                continue;

            var scalar = ProofLangCharacters.ScalarAt(text, index, out var width);
            index += width - 1;
            if (!ProofExportText.IsHidden(scalar))
                continue;

            found = true;
            Bump(Characters, $"U+{scalar:X4}");
        }

        FilesWithCharacters += found ? 1 : 0;
    }

    private void CountTokens(ProofLangText read, string name)
    {
        var tokens = read.Tokens;
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            Bump(Kinds, token.Kind.ToString());
            var behindSymbol = index > 0 && tokens[index - 1].Kind == ProofLangTokenKind.Symbol ? read.Span(tokens[index - 1]).ToString() : null;

            if (token.Kind is ProofLangTokenKind.LineComment or ProofLangTokenKind.BlockComment or ProofLangTokenKind.DocComment or ProofLangTokenKind.ModuleDoc && behindSymbol != null)
                Bump(CommentsBehindSymbols, behindSymbol!);

            if (token.Kind == ProofLangTokenKind.Character && behindSymbol != null)
                Bump(CharactersBehindSymbols, behindSymbol);

            if (token.Kind == ProofLangTokenKind.HashWord)
                Bump(HashWords, read.Span(token).ToString());

            if (!token.Unsure)
                continue;

            var kind = token.Kind switch
            {
                ProofLangTokenKind.String => "a string with a brace that is not read as interpolated",
                ProofLangTokenKind.StringPiece => "a piece of an interpolated string",
                ProofLangTokenKind.Character => "a character literal that quotes, behind a symbol",
                ProofLangTokenKind.Symbol => "an apostrophe behind a symbol that takes none",
                _ => "a comment directly behind a symbol"
            };
            Bump(Unsure, kind);
            if (token.Kind is ProofLangTokenKind.String or ProofLangTokenKind.StringPiece)
                continue;

            if (token.Kind == ProofLangTokenKind.Symbol)
                Bump(ApostrophesBehind, behindSymbol ?? "?");

            Keep(UnsureKept, $"{kind}: {behindSymbol}", $"{name}:{token.Line}: {Snippet(read.Text, token.Offset)}");
        }
    }

    private void CountCommands(ProofLangText read)
    {
        var code = read.Code;
        var commands = ProofLangSplitter.Split(read);
        var taken = new bool[code.Length];
        Commands += commands.Count;
        for (var index = 0; index < commands.Count; index++)
        {
            var command = commands[index];
            var head = read.CodeToken(command.Head);
            read.IsIn(head, ProofLangWords.COMMANDS, out var length);
            Bump(Heads, read.Text.Substring(head.Offset, head.Kind == ProofLangTokenKind.HashWord ? head.Length : length));
            for (var at = command.Start; at <= command.Head; at++)
                taken[at] = true;

            CountOptions(read, command, index + 1 < commands.Count ? commands[index + 1].Start : code.Length);
        }

        for (var at = 0; at < code.Length; at++)
        {
            var token = read.CodeToken(at);
            if (token.Offset > 0 && read.Text[token.Offset - 1] != LINE_FEED)
                continue;

            // A hash sign at the start of a line that starts no command of the table: a hash command the table may lack.
            if (read.IsSymbol(token, HASH) && at + 1 < code.Length && read.CodeToken(at + 1) is { Kind: ProofLangTokenKind.Name } name && name.Offset == token.End)
                Bump(HashSignsAtLineStart, HASH + read.Span(name).ToString());

            if (taken[at] || !read.IsWord(token))
                continue;

            // A keyword of the tables that starts no command here (an `open ... in` inside a term) is no unknown word.
            if (!read.IsIn(token, ProofLangWords.COMMANDS) && !read.IsIn(token, ProofLangWords.MODIFIERS))
                Bump(Words, read.Span(token).ToString());
        }
    }

    /// <summary>
    /// Counts the options set by a prefix (<c>set_option ... in</c>) in a command: in the proofs
    /// of a declaration (before its keyword or inside it), or anywhere else.
    /// </summary>
    private void CountOptions(ProofLangText read, ProofLangCommand command, int end)
    {
        var head = read.CodeToken(command.Head);
        var counts = read.IsWord(head) && read.IsIn(head, ProofLangWords.DECLARATIONS) ? OptionsInDeclarations : OptionsElsewhere;
        for (var at = command.Start; at + 1 < end; at++)
        {
            if (at != command.Head && read.IsWord(read.CodeToken(at), ProofLangWords.SET_OPTION) && read.CodeToken(at + 1).Kind == ProofLangTokenKind.Name)
                Bump(counts, read.Span(read.CodeToken(at + 1)).ToString());
        }
    }

    private static string Snippet(string text, int offset)
    {
        var start = text.LastIndexOf(LINE_FEED, Math.Max(0, offset - 1)) + 1;
        var end = text.IndexOf(LINE_FEED, offset);
        var line = text[start..(end < 0 ? text.Length : end)];
        return ProofLangRuns.Shown(line.Length > SNIPPET_CHARACTERS ? line[..SNIPPET_CHARACTERS] : line);
    }

    private static void Keep(Dictionary<string, List<string>> kept, string kind, string example)
    {
        if (!kept.TryGetValue(kind, out var examples))
            kept[kind] = examples = [];

        if (examples.Count < MOST_KEPT_OF_A_KIND)
            examples.Add(example);
    }

    private static void Bump(Dictionary<string, long> counts, string key)
    {
        counts[key] = counts.GetValueOrDefault(key) + 1;
    }

    #endregion

    #region Properties

    /// <summary>The files read.</summary>
    public int Files { get; private set; }

    /// <summary>Their bytes.</summary>
    public long Bytes { get; private set; }

    /// <summary>Their tokens.</summary>
    public long Tokens { get; private set; }

    /// <summary>Their commands.</summary>
    public long Commands { get; private set; }

    /// <summary>The files the lexer could not read to their end.</summary>
    public int Faults { get; private set; }

    /// <summary>The first of those by reason, each with its place and its line.</summary>
    public Dictionary<string, List<string>> FaultsKept { get; } = new(StringComparer.Ordinal);

    /// <summary>The files that are no UTF-8.</summary>
    public List<string> NotUtf8 { get; } = [];

    /// <summary>The files whose tokens are not the file.</summary>
    public List<string> NotPieces { get; } = [];

    /// <summary>The files that hold a character a text of an item may not hold.</summary>
    public int FilesWithCharacters { get; private set; }

    /// <summary>Those characters, each with how often it stands in the files.</summary>
    public Dictionary<string, long> Characters { get; } = new(StringComparer.Ordinal);

    /// <summary>The tokens by kind.</summary>
    public Dictionary<string, long> Kinds { get; } = new(StringComparer.Ordinal);

    /// <summary>The tokens the lexer is not sure of, by what they are.</summary>
    public Dictionary<string, long> Unsure { get; } = new(StringComparer.Ordinal);

    /// <summary>The symbols an apostrophe stands directly behind that the lexer's table does not hold.</summary>
    public Dictionary<string, long> ApostrophesBehind { get; } = new(StringComparer.Ordinal);

    /// <summary>The first apostrophes and comments the lexer is not sure of, by the symbol they stand behind, each with its place and its line.</summary>
    public Dictionary<string, List<string>> UnsureKept { get; } = new(StringComparer.Ordinal);

    /// <summary>The symbols a comment stands directly behind, without a blank.</summary>
    public Dictionary<string, long> CommentsBehindSymbols { get; } = new(StringComparer.Ordinal);

    /// <summary>The symbols a character literal stands directly behind.</summary>
    public Dictionary<string, long> CharactersBehindSymbols { get; } = new(StringComparer.Ordinal);

    /// <summary>The commands of a hash sign, by the entry of the table.</summary>
    public Dictionary<string, long> HashWords { get; } = new(StringComparer.Ordinal);

    /// <summary>The hash signs at the start of a line, a name directly behind, that start no command of the table: the sign and the name.</summary>
    public Dictionary<string, long> HashSignsAtLineStart { get; } = new(StringComparer.Ordinal);

    /// <summary>The options set by <c>set_option ... in</c> in a declaration, before its keyword or inside it: what proofs set.</summary>
    public Dictionary<string, long> OptionsInDeclarations { get; } = new(StringComparer.Ordinal);

    /// <summary>The options set by <c>set_option ... in</c> in any other command.</summary>
    public Dictionary<string, long> OptionsElsewhere { get; } = new(StringComparer.Ordinal);

    /// <summary>The commands by their keyword.</summary>
    public Dictionary<string, long> Heads { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The words that start a line and that the splitter took for no command: no keyword of its
    /// table, and no part of what stands before one (a modifier, a prefix).
    /// </summary>
    public Dictionary<string, long> Words { get; } = new(StringComparer.Ordinal);

    #endregion
}
