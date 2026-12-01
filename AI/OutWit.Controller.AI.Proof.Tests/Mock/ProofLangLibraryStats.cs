using System.Text;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// What a reading of the sources of Lean, of Mathlib's libraries and of Mathlib comes to, for
/// the tables of the language layer: the hash atoms those sources declare as syntax, and the
/// files that start a process, reach the network, read or write a file, or read the machine's
/// environment. Nothing of it runs: the files are read.
/// <para>
/// An atom is a string literal that is a hash sign and a word (<c>"#eval "</c>). It is declared
/// when it stands in a command that declares syntax (<c>syntax</c>, <c>elab</c>, <c>macro</c>
/// and their kin) or in a command that builds a parser (<c>leading_parser</c>,
/// <c>trailing_parser</c>), by the splitter's reading; anywhere else (a message, a list of
/// names) it is only counted.
/// </para>
/// </summary>
internal sealed class ProofLangLibraryStats
{
    #region Constants

    private const string LEADING_PARSER = "leading_parser";
    private const string TRAILING_PARSER = "trailing_parser";
    private const char HASH = '#';
    private const char BLANK = ' ';

    /// <summary>The keywords of the commands that declare syntax.</summary>
    private static readonly HashSet<string> DECLARING = new(StringComparer.Ordinal)
    {
        "syntax", "macro", "elab", "elab_rules", "macro_rules", "notation", "notation3", "infix", "infixl", "infixr", "prefix", "postfix", "binder_predicate"
    };

    /// <summary>A hash sign and a word, as an entry of the table is made.</summary>
    private static readonly Regex WORD = new("^#[A-Za-z_][A-Za-z0-9_'!?]*$", RegexOptions.CultureInvariant);

    /// <summary>What a line of a source holds that starts a process, reaches the network, reads or writes a file, or reads the environment.</summary>
    private static readonly (string Kind, Regex Pattern)[] REACHES =
    [
        ("process", new Regex(@"\bIO\.Process\b|\bProcess\.(spawn|output|run)\b", RegexOptions.CultureInvariant)),
        ("network", new Regex(@"\bcurl\b|\bwget\b|\bSocket\b|\bHttp[A-Z]\w*", RegexOptions.CultureInvariant)),
        ("file read", new Regex(@"\bIO\.FS\.(readFile|readBinFile|lines|Handle\.mk)\b|\binclude_str\b", RegexOptions.CultureInvariant)),
        ("file write", new Regex(@"\bIO\.FS\.(writeFile|writeBinFile|createDirAll|removeFile|removeDirAll|rename)\b", RegexOptions.CultureInvariant)),
        ("environment", new Regex(@"\bIO\.getEnv\b", RegexOptions.CultureInvariant))
    ];

    #endregion

    #region Functions

    /// <summary>Reads one file into the counts.</summary>
    /// <param name="tree">The source the file belongs to: <c>lean</c>, a package's name, <c>mathlib</c>.</param>
    /// <param name="name">The file's path in its source.</param>
    /// <param name="bytes">The file.</param>
    public void Add(string tree, string name, byte[] bytes)
    {
        Files++;
        Bytes += bytes.Length;
        var text = Encoding.UTF8.GetString(bytes);
        var place = $"{tree}:{name}";
        var read = ProofLangLexer.Read(text);
        if (read.Fault is { } fault)
            Faults.Add($"{place}:{fault.Line}: {fault.Reason}");

        CountAtoms(tree, place, read);
        CountReaches(place, text);
        Readers.Add(place, read);
    }

    #endregion

    #region Tools

    private void CountAtoms(string tree, string place, ProofLangText read)
    {
        var commands = ProofLangSplitter.Split(read);
        var code = read.Code;
        var next = 0;
        var head = "";
        var parser = false;
        for (var at = 0; at < code.Length; at++)
        {
            while (next < commands.Count && commands[next].Start <= at)
            {
                head = read.Span(read.CodeToken(commands[next].Head)).ToString();
                parser = false;
                next++;
            }

            var token = read.CodeToken(at);
            if (read.IsWord(token, LEADING_PARSER) || read.IsWord(token, TRAILING_PARSER))
                parser = true;

            if (token.Kind != ProofLangTokenKind.String || token.Length < 3)
                continue;

            var content = read.Span(token)[1..^1].Trim(BLANK).ToString();
            if (content.Length < 2 || content[0] != HASH || content.Contains(BLANK))
                continue;

            var declared = DECLARING.Contains(head) || parser;
            if (!declared)
            {
                Note(Mentioned, content, place);
                continue;
            }

            if (!WORD.IsMatch(content))
            {
                Note(DeclaredOther, content, place);
                continue;
            }

            Note(Declared, content, place);
            if (!DeclaredBy.TryGetValue(content, out var trees))
                DeclaredBy[content] = trees = new SortedSet<string>(StringComparer.Ordinal);

            trees.Add(tree);
        }
    }

    private void CountReaches(string place, string text)
    {
        foreach (var (kind, pattern) in REACHES)
        {
            var count = pattern.Count(text);
            if (count == 0)
                continue;

            if (!Reaches.TryGetValue(kind, out var files))
                Reaches[kind] = files = new SortedDictionary<string, int>(StringComparer.Ordinal);

            files[place] = count;
        }
    }

    private static void Note(SortedDictionary<string, SortedSet<string>> atoms, string atom, string place)
    {
        if (!atoms.TryGetValue(atom, out var places))
            atoms[atom] = places = new SortedSet<string>(StringComparer.Ordinal);

        places.Add(place);
    }

    #endregion

    #region Properties

    /// <summary>The files read.</summary>
    public int Files { get; private set; }

    /// <summary>Their bytes.</summary>
    public long Bytes { get; private set; }

    /// <summary>The files the lexer could not read to their end, with the place and the reason: an atom behind the place is not seen.</summary>
    public List<string> Faults { get; } = [];

    /// <summary>The atoms of a hash sign and a word declared as syntax, each with the files that declare it.</summary>
    public SortedDictionary<string, SortedSet<string>> Declared { get; } = new(StringComparer.Ordinal);

    /// <summary>The sources that declare each atom of <see cref="Declared"/>.</summary>
    public SortedDictionary<string, SortedSet<string>> DeclaredBy { get; } = new(StringComparer.Ordinal);

    /// <summary>The atoms of a hash sign and no word declared as syntax (<c>#[</c>), each with its files.</summary>
    public SortedDictionary<string, SortedSet<string>> DeclaredOther { get; } = new(StringComparer.Ordinal);

    /// <summary>The string literals of a hash sign that stand outside any declaration of syntax, each with its files.</summary>
    public SortedDictionary<string, SortedSet<string>> Mentioned { get; } = new(StringComparer.Ordinal);

    /// <summary>By what a file reaches (a process, the network, a file, the environment), the files and how many lines of each.</summary>
    public SortedDictionary<string, SortedDictionary<string, int>> Reaches { get; } = new(StringComparer.Ordinal);

    /// <summary>The census of the syntax that reads text by rules of its own.</summary>
    public ProofLangReaderStats Readers { get; } = new();

    #endregion
}
