using System.Diagnostics;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang.Real;

/// <summary>
/// All of Mathlib's sources at the pinned commit, read by the lexer and cut by the splitter:
/// the evidence that the lexer reads real Lean, taken without Lean. Every file is read to its
/// end without a refusal, its tokens are the file, and what the reading counted is pinned: the
/// files and the bytes, the commands by their keyword, the words at the start of a line that
/// the splitter took for no command (where a command keyword its table does not hold would
/// show), the hash signs at the start of a line that start no command of the table of hash
/// commands (none), the options the proofs set with <c>set_option ... in</c> (every option a
/// text may set among them), and the stretches the lexer is not sure of. The sources are not in the repository:
/// the job "texts" of the workflow fetches them, and here a missing folder is a failure on the
/// build server and a skip elsewhere.
/// </summary>
[TestFixture]
[Category(CATEGORY)]
[NonParallelizable]
public sealed class ProofLangSourcesTests
{
    #region Constants

    /// <summary>The category of the test that needs Mathlib's sources.</summary>
    public const string CATEGORY = "Sources";

    private const string PATTERN = "*.lean";
    private const string COMMANDS_FILE = "sources-commands.tsv";
    private const string WORDS_FILE = "sources-words.tsv";
    private const string OPTIONS_FILE = "sources-options.tsv";
    private const int WORDS_KEPT = 100;
    private const int OPTIONS_KEPT = 100;
    private const int SHOWN = 25;
    private const char COLUMN = '\t';

    /// <summary>The files of the pinned commit, and their bytes.</summary>
    private const int FILES = 9_324;
    private const long BYTES = 103_652_878;

    /// <summary>All of it is read in a few seconds; this is the bound a slow runner is held to.</summary>
    private static readonly TimeSpan TIME = TimeSpan.FromSeconds(30);

    /// <summary>The characters a text of an item may not hold, as the sources hold them: two, in one file of the library's own tests.</summary>
    private static readonly Dictionary<string, long> CHARACTERS = new() { ["U+206B"] = 1, ["U+206C"] = 1 };

    /// <summary>
    /// The stretches the lexer is not sure of, by what they are. The strings with a brace are
    /// the messages of the library's own programs. The apostrophes stand behind notations that
    /// hold only where a namespace is opened (the equality and the quantifiers of a first-order
    /// formula, a product of maps of vectors of types) and behind notations that four files
    /// make for themselves. No comment stands directly behind a symbol other than a bracket or
    /// a comma.
    /// </summary>
    private static readonly Dictionary<string, long> UNSURE = new()
    {
        ["a piece of an interpolated string"] = 2_907,
        ["a string with a brace that is not read as interpolated"] = 759,
        ["an apostrophe behind a symbol that takes none"] = 97
    };

    #endregion

    #region Source Tests

    [Test]
    public void AllOfMathlibsSourcesAreReadTest()
    {
        var folder = ProofLangData.RequireSources();
        var stats = new ProofLangSourceStats();
        var watch = Stopwatch.StartNew();
        foreach (var file in Directory.EnumerateFiles(folder, PATTERN, SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            stats.Add(Path.GetRelativePath(folder, file).Replace('\\', '/'), File.ReadAllBytes(file));

        watch.Stop();
        var words = stats.Words.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Take(WORDS_KEPT).ToList();
        var options = stats.OptionsInDeclarations.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Take(OPTIONS_KEPT).ToList();
        Print(stats, watch.Elapsed, words);
        PrintOptions(stats, options);

        Assert.Multiple(() =>
        {
            Assert.That(stats.FaultsKept, Is.Empty, "no file is refused by the lexer");
            Assert.That(stats.Faults, Is.EqualTo(0));
            Assert.That(stats.NotPieces, Is.Empty, "the tokens of every file are the file");
            Assert.That(stats.NotUtf8, Is.Empty);
            Assert.That(stats.Files, Is.EqualTo(FILES));
            Assert.That(stats.Bytes, Is.EqualTo(BYTES));
            Assert.That(stats.Characters, Is.EquivalentTo(CHARACTERS), "the characters an item's text may not hold");
            Assert.That(stats.Unsure, Is.EquivalentTo(UNSURE), "what the lexer is not sure of");
            Assert.That(stats.Heads, Is.EquivalentTo(Pinned(COMMANDS_FILE)), "the commands by their keyword");
            Assert.That(words, Is.EqualTo(Pinned(WORDS_FILE).ToList()), "the words at the start of a line that start no command");
            Assert.That(stats.HashSignsAtLineStart, Is.Empty, "a hash sign that starts a line starts a command of the table");
            Assert.That(options, Is.EqualTo(Pinned(OPTIONS_FILE).ToList()), "the options the proofs set with set_option ... in");
            foreach (var option in ProofLangOptions.ALLOWED)
                Assert.That(stats.OptionsInDeclarations.GetValueOrDefault(option), Is.Positive, $"{option}, an option a text may set, is set by proofs of Mathlib");

            Assert.That(watch.Elapsed, Is.LessThan(TIME));
        });
    }

    #endregion

    #region Tools

    private static void Print(ProofLangSourceStats stats, TimeSpan elapsed, List<KeyValuePair<string, long>> words)
    {
        var output = TestContext.Out;
        output.WriteLine($"{stats.Files} files, {stats.Bytes} bytes, {stats.Tokens} tokens, {stats.Commands} commands in {elapsed.TotalSeconds:F1} s: {stats.Bytes / 1e6 / Math.Max(0.001, elapsed.TotalSeconds):F0} MB/s");
        output.WriteLine($"refused by the lexer: {stats.Faults} file(s); no UTF-8: {stats.NotUtf8.Count}; tokens that are not the file: {stats.NotPieces.Count}");
        foreach (var (reason, faults) in stats.FaultsKept)
        {
            foreach (var fault in faults)
                output.WriteLine($"  FAULT {reason} {fault}");
        }

        output.WriteLine($"files with a character an item's text may not hold: {stats.FilesWithCharacters}");
        Table(output, "CHARACTER", stats.Characters, int.MaxValue);
        Table(output, "KIND", stats.Kinds, int.MaxValue);
        Table(output, "UNSURE", stats.Unsure, int.MaxValue);
        Table(output, "APOSTROPHE-BEHIND", stats.ApostrophesBehind, int.MaxValue);
        foreach (var (kind, examples) in stats.UnsureKept)
        {
            foreach (var example in examples)
                output.WriteLine($"  UNSURE {ProofLangRuns.Shown(kind)} {example}");
        }

        Table(output, "COMMENT-BEHIND", stats.CommentsBehindSymbols, SHOWN);
        Table(output, "CHARACTER-BEHIND", stats.CharactersBehindSymbols, SHOWN);
        Table(output, "HASH", stats.HashWords, int.MaxValue);
        Table(output, "COMMAND", stats.Heads, int.MaxValue);
        output.WriteLine($"words at the start of a line that start no command: {stats.Words.Count} different, {stats.Words.Values.Sum()} in all; the most frequent {words.Count}:");
        foreach (var (word, count) in words)
            output.WriteLine($"WORD{COLUMN}{word}{COLUMN}{count}");
    }

    private static void PrintOptions(ProofLangSourceStats stats, List<KeyValuePair<string, long>> options)
    {
        var output = TestContext.Out;
        var unused = ProofLangHashCommands.ALL.Where(entry => !stats.HashWords.ContainsKey(entry)).Order(StringComparer.Ordinal).ToList();
        output.WriteLine($"entries of the table of hash commands no file uses: {unused.Count}: {string.Join(" ", unused)}");
        Table(output, "HASH-AT-LINE-START", stats.HashSignsAtLineStart, int.MaxValue);
        output.WriteLine($"options set by set_option ... in, in declarations: {stats.OptionsInDeclarations.Count} different, {stats.OptionsInDeclarations.Values.Sum()} in all; elsewhere: {stats.OptionsElsewhere.Count} different, {stats.OptionsElsewhere.Values.Sum()} in all");
        foreach (var (option, count) in options)
            output.WriteLine($"OPTION{COLUMN}{option}{COLUMN}{count}{(ProofLangOptions.ALLOWED.Contains(option) ? $"{COLUMN}allowed" : "")}");

        Table(output, "OPTION-ELSEWHERE", stats.OptionsElsewhere, int.MaxValue);
    }

    private static void Table(TextWriter output, string name, Dictionary<string, long> counts, int most)
    {
        foreach (var (key, count) in counts.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Take(most))
            output.WriteLine($"{name}{COLUMN}{ProofLangRuns.Shown(key)}{COLUMN}{count}");
    }

    /// <summary>A list of counts as committed beside the test: a name, a tab and a count on every line.</summary>
    private static IEnumerable<KeyValuePair<string, long>> Pinned(string file)
    {
        var path = ProofLangData.Committed(file);
        return !File.Exists(path)
            ? []
            : File.ReadAllLines(path).Where(line => line.Length > 0).Select(line => line.Split(COLUMN)).Select(cells => KeyValuePair.Create(cells[0], long.Parse(cells[1])));
    }

    #endregion
}
