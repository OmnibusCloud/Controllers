using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The census of the syntax that reads text by rules of its own: which parsers of the sources
/// read characters themselves, and which declarations of syntax use one, in which namespace and
/// whether scoped to it.
/// <para>
/// A reader is a definition that calls one of the primitives of Lean's parser that read
/// characters (<c>takeWhileFn</c>, <c>takeUntilFn</c>, <c>satisfyFn</c>, <c>rawFn</c>,
/// <c>rawCh</c>, <c>mkNodeToken</c> and their kin): its name is noted. A declaration of syntax
/// (<c>syntax</c>, <c>macro</c>, <c>elab</c>, <c>notation</c> and their kin, or a definition
/// with a parser attribute) uses a reader when its syntax names one: what stands before its
/// <c>=&gt;</c>, or all of it when it has none. It is scoped when <c>scoped</c> or <c>local</c>
/// stands before its keyword or in its attributes; its namespace is the namespaces open around
/// it, by the commands <c>namespace</c>, <c>section</c> and <c>end</c>. Readers are matched by
/// the last part of a name, after every file is read, since a reader and its use can stand in
/// two files.
/// </para>
/// </summary>
internal sealed class ProofLangReaderStats
{
    #region Constants

    private const string SCOPED = "scoped";
    private const string LOCAL = "local";
    private const string NAMESPACE = "namespace";
    private const string SECTION = "section";
    private const string END = "end";
    private const string PARSER_ATTRIBUTE = "_parser";
    private const string EQUALS = "=";
    private const string GREATER = ">";
    private const string ATTRIBUTES_OPEN = "@[";
    private const char DOT = '.';

    /// <summary>The primitives of Lean's parser that read characters themselves.</summary>
    private static readonly HashSet<string> PRIMITIVES = new(StringComparer.Ordinal)
    {
        "takeWhileFn", "takeWhile1Fn", "takeUntilFn", "satisfyFn", "rawFn", "chFn", "rawCh", "mkNodeToken", "strLitFnAux", "identFnAux"
    };

    /// <summary>The keywords of the commands that declare syntax.</summary>
    private static readonly HashSet<string> DECLARING = new(StringComparer.Ordinal)
    {
        "syntax", "macro", "elab", "notation", "notation3", "infix", "infixl", "infixr", "prefix", "postfix", "binder_predicate"
    };

    /// <summary>The keywords of the definitions that can be a reader, or a parser with an attribute.</summary>
    private static readonly HashSet<string> DEFINING = new(StringComparer.Ordinal) { "def", "abbrev" };

    #endregion

    #region Fields

    private readonly List<(string Namespace, bool Scoped, string Place, HashSet<string> Names)> m_declarations = [];

    #endregion

    #region Functions

    /// <summary>Reads the commands of one file.</summary>
    /// <param name="place">The file, as a message names it.</param>
    /// <param name="read">The file as the lexer read it.</param>
    public void Add(string place, ProofLangText read)
    {
        var commands = ProofLangSplitter.Split(read);
        var scopes = new List<(string Part, bool IsNamespace)>();
        for (var index = 0; index < commands.Count; index++)
        {
            var command = commands[index];
            var end = index + 1 < commands.Count ? commands[index + 1].Start : read.Code.Length;
            var head = read.Span(read.CodeToken(command.Head)).ToString();
            var name = Name(read, command.Head, end);
            if (head == NAMESPACE || head == SECTION)
            {
                scopes.AddRange((name ?? [""]).Select(part => (part, head == NAMESPACE)));
                continue;
            }

            if (head == END)
            {
                scopes.RemoveRange(Math.Max(0, scopes.Count - (name?.Count ?? 1)), Math.Min(scopes.Count, name?.Count ?? 1));
                continue;
            }

            var (scoped, parser) = Before(read, command);
            var at = $"{place}:{read.CodeToken(command.Start).Line}";
            if (DEFINING.Contains(head) && name != null && Uses(read, command.Head + 1, end, PRIMITIVES.Contains))
                Note(Readers, name[^1], at);

            if (DECLARING.Contains(head) || (DEFINING.Contains(head) && parser))
                m_declarations.Add((string.Join(DOT, scopes.Where(scope => scope.IsNamespace).Select(scope => scope.Part)), scoped, at, Names(read, command.Head + 1, end)));
        }
    }

    /// <summary>The declarations of syntax that use a reader, once every file is read.</summary>
    /// <returns>Each with its namespace, whether it is scoped, its place and the readers it names, in the order of reading.</returns>
    public List<(string Namespace, bool Scoped, string Place, string Uses)> Declarations()
    {
        return m_declarations
            .Select(declaration => (declaration.Namespace, declaration.Scoped, declaration.Place, Uses: declaration.Names.Where(name => Readers.ContainsKey(name) || PRIMITIVES.Contains(name)).Order(StringComparer.Ordinal).ToList()))
            .Where(declaration => declaration.Uses.Count > 0)
            .Select(declaration => (declaration.Namespace, declaration.Scoped, declaration.Place, string.Join(",", declaration.Uses)))
            .ToList();
    }

    #endregion

    #region Tools

    /// <summary>The name behind a command's keyword on its line; null when none stands there.</summary>
    private static List<string>? Name(ProofLangText read, int head, int end)
    {
        if (head + 1 >= end || read.CodeToken(head + 1) is not { Kind: ProofLangTokenKind.Name } name || name.Line != read.CodeToken(head).Line)
            return null;

        return read.Parts(name);
    }

    /// <summary>Whether <c>scoped</c> or <c>local</c> stands before a command's keyword, and whether an attribute of a parser does.</summary>
    private static (bool Scoped, bool Parser) Before(ProofLangText read, ProofLangCommand command)
    {
        var scoped = false;
        var parser = false;
        var attributes = false;
        for (var at = command.Start; at < command.Head; at++)
        {
            var token = read.CodeToken(at);
            attributes |= read.IsSymbol(token, ATTRIBUTES_OPEN);
            if (!read.IsWord(token))
                continue;

            var word = read.Span(token);
            scoped |= word.SequenceEqual(SCOPED) || word.SequenceEqual(LOCAL);
            parser |= attributes && word.EndsWith(PARSER_ATTRIBUTE);
        }

        return (scoped, parser);
    }

    /// <summary>Whether a name of a stretch of a command has a last part a test holds.</summary>
    private static bool Uses(ProofLangText read, int from, int end, Func<string, bool> holds)
    {
        for (var at = from; at < end; at++)
        {
            var token = read.CodeToken(at);
            if (token.Kind == ProofLangTokenKind.Name && holds(read.Parts(token)[^1]))
                return true;
        }

        return false;
    }

    /// <summary>The last parts of the names of a declaration's syntax: what stands before its <c>=&gt;</c>, or all of it.</summary>
    private static HashSet<string> Names(ProofLangText read, int from, int end)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var at = from; at < end; at++)
        {
            var token = read.CodeToken(at);
            if (read.IsSymbol(token, EQUALS) && at + 1 < end && read.CodeToken(at + 1) is var next && read.IsSymbol(next, GREATER) && next.Offset == token.End)
                break;

            if (token.Kind == ProofLangTokenKind.Name)
                names.Add(read.Parts(token)[^1]);
        }

        return names;
    }

    private static void Note(SortedDictionary<string, SortedSet<string>> notes, string key, string place)
    {
        if (!notes.TryGetValue(key, out var places))
            notes[key] = places = new SortedSet<string>(StringComparer.Ordinal);

        places.Add(place);
    }

    #endregion

    #region Properties

    /// <summary>The readers: the definitions that call a primitive that reads characters, by the last part of their names, each with its places.</summary>
    public SortedDictionary<string, SortedSet<string>> Readers { get; } = new(StringComparer.Ordinal);

    #endregion
}
