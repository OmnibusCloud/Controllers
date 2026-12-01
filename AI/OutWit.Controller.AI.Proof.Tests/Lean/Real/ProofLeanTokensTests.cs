using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Processes;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// The lexer of the language layer against Lean's own reading of the same texts: the 646 golden
/// challenges and solutions, and a fixed sample of Mathlib's files (those whose path's SHA-256
/// starts with a zero: a sixteenth, spread over the library by chance, and the same on every
/// run), each read by Lean's reader of tokens with the profile's table (the tool
/// <c>WitProofTokens.lean</c>). Every comment the lexer reads must be a stretch Lean skips, every
/// documentation comment, string, character, number, name and command of a hash sign one of
/// Lean's tokens; every other case is listed. And no spelling the layer refuses (a refused word, a
/// refused attribute, a command of a hash sign of its table) is one of Lean's tokens at a place
/// where the lexer read something else: the count of such tokens is printed by spelling, and the
/// test fails on any. Lean's reading is the same on every platform, so it
/// runs on Linux. The tables of the profile's environment come from the same run
/// (<see cref="ProofLeanTablesTests"/>).
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[NonParallelizable]
public sealed class ProofLeanTokensTests
{
    #region Constants

    private const string TOOL = "WitProofTokens.lean";
    private const string MATHLIB_VARIABLE = "PROOF_LEAN_MATHLIB";
    private const string OPEN = "open ";
    private const int SHOWN = 60;
    private const int GROUPS = 60;

    /// <summary>The kinds whose difference is only where a token ends: Lean reads the stretch as code either way.</summary>
    private static readonly HashSet<string> BOUNDARIES = [nameof(ProofLangTokenKind.Name), nameof(ProofLangTokenKind.Number), nameof(ProofLangTokenKind.Tag)];

    private static readonly TimeSpan CAP = TimeSpan.FromMinutes(45);

    private static readonly Regex OPENED = new(@"^\s*(?:open|namespace)\s+(?!.*\bin\s*$)(.+?)\s*$", RegexOptions.Multiline);

    /// <summary>The words and the attributes the layer refuses by their spelling.</summary>
    private static readonly FrozenSet<string> REFUSED_WORDS = ProofLangWords.REFUSED.Concat(ProofLangWords.REFUSED_ATTRIBUTES).ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Every spelling the layer refuses: those words and attributes, and every command of a hash sign of its table.</summary>
    private static readonly FrozenSet<string> REFUSED = REFUSED_WORDS.Concat(ProofLangHashCommands.ALL).ToFrozenSet(StringComparer.Ordinal);

    #endregion

    #region Fields

    private static readonly Lazy<(List<(string Name, string Text)> Texts, List<ProofLeanReading> Readings, string Tables)> RUN = new(Run);

    #endregion

    #region Tests

    [Test]
    public void EveryCommentStringAndNameOfTheLexerIsLeansTest()
    {
        if (!OperatingSystem.IsLinux())
            Assert.Pass("Lean's reading of a text is the same on every platform: it is compared on Linux.");

        var (texts, readings, _) = RUN.Value;
        var compared = new Dictionary<string, int>(StringComparer.Ordinal);
        var differences = new List<(string Kind, string Group, string Where, bool Golden)>();
        var errors = new List<(string Message, string Where)>();
        var faults = 0;
        for (var index = 0; index < texts.Count; index++)
        {
            var (name, text) = texts[index];
            var reading = readings[index];
            var golden = !name.StartsWith("Mathlib/", StringComparison.Ordinal);
            errors.AddRange(reading.Errors.Select(error => (Cut(error.Message, 70), $"{name} byte {error.At}")));
            var read = ProofLangLexer.Read(text);
            faults += read.Fault != null ? 1 : 0;
            foreach (var token in read.Tokens)
            {
                var rule = Rule(token.Kind);
                if (rule == null)
                    continue;

                compared[token.Kind.ToString()] = compared.GetValueOrDefault(token.Kind.ToString()) + 1;
                var (start, end) = (reading.Byte(token.Offset), reading.Byte(token.End));
                var lean = reading.TokenAt(start, end);
                var holds = rule switch
                {
                    "skipped" => reading.IsSkipped(start, end) || lean == "doc",
                    "doc" => lean == "doc",
                    "piece" => lean == "piece",
                    _ => lean != null
                };
                if (holds)
                    continue;

                var shown = Cut(text.Substring(token.Offset, Math.Min(token.Length, SHOWN)), 30);
                differences.Add((token.Kind.ToString(), $"the lexer's {token.Kind}{(token.Unsure ? " (unsure)" : "")} \"{shown}\" against Lean's {reading.Overlapping(start, end)}",
                    $"{name} line {token.Line}", golden));
            }
        }

        var hidden = differences.Where(entry => !BOUNDARIES.Contains(entry.Kind)).ToList();
        TestContext.Out.WriteLine($"{texts.Count} texts; the lexer stopped at a fault in {faults}; Lean's reader of tokens met {errors.Count} errors");
        TestContext.Out.WriteLine("tokens of the lexer compared: " + string.Join(", ", compared.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key} {pair.Value}")));
        TestContext.Out.WriteLine($"differences: {differences.Count} ({differences.Count(entry => entry.Golden)} in the golden texts): "
            + string.Join(", ", differences.GroupBy(entry => entry.Kind).Select(group => $"{group.Key} {group.Count()}")));
        TestContext.Out.WriteLine($"of them a comment, a string, a character, a piece of a string, a quoted name or a hash command that is not Lean's: {hidden.Count}");
        foreach (var group in differences.GroupBy(entry => entry.Group).OrderByDescending(group => group.Count()).Take(GROUPS))
            TestContext.Out.WriteLine($"  {group.Count()}: {group.Key}; first at {group.First().Where}");

        TestContext.Out.WriteLine("errors of Lean's reader of tokens, by message:");
        foreach (var group in errors.GroupBy(entry => entry.Message).OrderByDescending(group => group.Count()).Take(GROUPS))
            TestContext.Out.WriteLine($"  {group.Count()}: {group.Key}; first at {group.First().Where}");

        var (spelled, misread) = RefusedSpellings(texts, readings);
        TestContext.Out.WriteLine($"Lean's tokens spelled as the layer refuses: {spelled.Values.Sum()}, by spelling: {Counts(spelled)}");
        TestContext.Out.WriteLine($"of them where the lexer read something else: {misread.Count}, by spelling: "
            + Counts(misread.GroupBy(entry => entry.Spelling, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal)));
        foreach (var (spelling, where) in misread.Take(GROUPS))
            TestContext.Out.WriteLine($"  {spelling}: {where}");

        Assert.Multiple(() =>
        {
            Assert.That(readings, Has.Count.EqualTo(texts.Count), "Lean read every text");
            Assert.That(hidden.Select(entry => $"{entry.Where}: {entry.Group}"), Is.Empty, "every stretch the lexer takes for text is text for Lean");
            Assert.That(misread.Select(entry => $"{entry.Spelling}: {entry.Where}"), Is.Empty, "no spelling the layer refuses is Lean's token where the lexer read something else");
        });
    }

    #endregion

    #region Tools

    /// <summary>What a token of the lexer must be in Lean's reading; null: not compared.</summary>
    private static string? Rule(ProofLangTokenKind kind)
    {
        return kind switch
        {
            ProofLangTokenKind.LineComment or ProofLangTokenKind.BlockComment or ProofLangTokenKind.ModuleDoc => "skipped",
            ProofLangTokenKind.DocComment => "doc",
            ProofLangTokenKind.StringPiece => "piece",
            ProofLangTokenKind.String or ProofLangTokenKind.RawString or ProofLangTokenKind.Character or ProofLangTokenKind.Number
                or ProofLangTokenKind.Name or ProofLangTokenKind.NameLiteral or ProofLangTokenKind.HashWord or ProofLangTokenKind.Tag => "token",
            _ => null
        };
    }

    /// <summary>The texts, and Lean's reading of each, from one run of the tool; the tables beside.</summary>
    private static (List<(string Name, string Text)> Texts, List<ProofLeanReading> Readings, string Tables) Run()
    {
        var profile = ProofLeanData.RequireProfile();
        var setup = ProofLeanData.WithPrelude(profile, out var build);
        Assert.That(build.Built, Is.True, "the controller's Lean module was not built: " + build.Said);

        var work = Path.Combine(ProofLeanData.Work(), "tokens");
        Directory.CreateDirectory(work);
        var texts = new List<(string Name, string Text, List<string> Opens)>();
        foreach (var line in File.ReadLines(ProofLangData.RequireGolden()))
        {
            using var item = JsonDocument.Parse(line);
            var id = item.RootElement.GetProperty("id").GetString()!;
            var opens = item.RootElement.GetProperty("opens").EnumerateArray().Select(open => open.GetString()!)
                .Select(open => open.StartsWith(OPEN, StringComparison.Ordinal) ? open[OPEN.Length..] : open).ToList();
            texts.Add((id + "/challenge", item.RootElement.GetProperty("challenge").GetString()!, opens));
            texts.Add((id + "/solution", item.RootElement.GetProperty("solution").GetString()!, opens));
        }

        var mathlib = Environment.GetEnvironmentVariable(MATHLIB_VARIABLE) ?? "";
        Assert.That(Directory.Exists(Path.Combine(mathlib, "Mathlib")), Is.True, $"Mathlib's sources ({MATHLIB_VARIABLE})");
        var sampled = Directory.EnumerateFiles(Path.Combine(mathlib, "Mathlib"), "*.lean", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(mathlib, path).Replace('\\', '/'))
            .Where(path => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(path))).StartsWith('0'))
            .Order(StringComparer.Ordinal).ToList();
        foreach (var path in sampled)
        {
            var text = File.ReadAllText(Path.Combine(mathlib, path), new UTF8Encoding(false));
            var opens = OPENED.Matches(text).Select(match => match.Groups[1].Value).Where(entry => !entry.Contains("--", StringComparison.Ordinal)).Distinct().ToList();
            texts.Add((path, text, opens));
        }

        TestContext.Out.WriteLine($"texts: {texts.Count} ({texts.Count - sampled.Count} golden, {sampled.Count} of Mathlib's files, {sampled.Sum(path => new FileInfo(Path.Combine(mathlib, path)).Length)} bytes of them)");

        var input = Path.Combine(work, "in.jsonl");
        var output = Path.Combine(work, "out.jsonl");
        var tables = Path.Combine(work, "tables.json");
        File.WriteAllLines(input, texts.Select(text => JsonSerializer.Serialize(new { name = text.Name, text = text.Text, opens = text.Opens })), new UTF8Encoding(false));
        File.Copy(Path.Combine(ProofTestPaths.TestsFolder(), "Lean", "Real", TOOL), Path.Combine(work, TOOL), overwrite: true);

        var environment = new Dictionary<string, string>(ProofLeanEnvironment.For(setup, work, ""))
        {
            ["WIT_TOKENS_IN"] = input,
            ["WIT_TOKENS_OUT"] = output,
            ["WIT_TOKENS_TABLES"] = tables
        };
        var said = new ProofProcessLinesSink();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = setup.Lean,
            Arguments = ["-DElab.async=false", TOOL],
            Folder = work,
            Environment = environment,
            WallCap = CAP
        }, said);
        TestContext.Out.WriteLine($"the tool: {result.Ending}, exit {result.ExitCode}, {watch.Elapsed.TotalSeconds:F0} s, {result.PeakMemory >> 20} MiB");
        foreach (var line in said.Lines.Take(40))
            TestContext.Out.WriteLine("  " + (line.Length > 300 ? line[..300] : line));

        Assert.That(result.Ending == ProofProcessEnding.Exited && result.ExitCode == 0, Is.True, "the tool ran to its end: " + result.ErrorTail);
        var readings = File.ReadLines(output).Select((line, index) => new ProofLeanReading(texts[index].Text, JsonDocument.Parse(line).RootElement.Clone())).ToList();
        return (texts.Select(text => (text.Name, text.Text)).ToList(), readings, File.ReadAllText(tables));
    }

    /// <summary>
    /// Lean's tokens spelled as the layer refuses, counted by spelling, and those of them at a
    /// place where the lexer read something else: Lean's stretch is not exactly a token the rules
    /// read as that spelling (a name of one plain part, with a percent sign behind it where the list
    /// holds the word so, or a command of a hash sign). A text the lexer stopped in is refused
    /// whole, so what stands behind its fault is not looked at.
    /// </summary>
    private static (Dictionary<string, int> Spelled, List<(string Spelling, string Where)> Misread) RefusedSpellings(List<(string Name, string Text)> texts, List<ProofLeanReading> readings)
    {
        var longest = REFUSED.Max(spelling => Encoding.UTF8.GetByteCount(spelling));
        var spelled = new Dictionary<string, int>(StringComparer.Ordinal);
        var misread = new List<(string Spelling, string Where)>();
        for (var index = 0; index < texts.Count; index++)
        {
            var reading = readings[index];
            var read = ProofLangLexer.Read(texts[index].Text);
            var stop = read.Fault is { } fault ? reading.Byte(fault.Offset) : int.MaxValue;
            var starts = read.Tokens.ToDictionary(token => reading.Byte(token.Offset));
            foreach (var (start, end, spelling) in reading.Spelled(longest))
            {
                if (start >= stop || !REFUSED.Contains(spelling))
                    continue;

                spelled[spelling] = spelled.GetValueOrDefault(spelling) + 1;
                var found = starts.TryGetValue(start, out var token);
                if (found && IsReadAs(read, reading, token, end, spelling))
                    continue;

                var lexer = found ? $"{token.Kind} \"{Cut(read.Text.Substring(token.Offset, Math.Min(token.Length, SHOWN)), 30)}\"" : "no token that starts there";
                misread.Add((spelling, $"{texts[index].Name} byte {start}: the lexer's {lexer}"));
            }
        }

        return (spelled, misread);
    }

    /// <summary>Whether the lexer's token at the start of Lean's is what the rules read as Lean's spelling, to Lean's end.</summary>
    private static bool IsReadAs(ProofLangText read, ProofLeanReading reading, ProofLangToken token, int end, string spelling)
    {
        if (spelling[0] == ProofLangHashCommands.HASH)
            return token.Kind == ProofLangTokenKind.HashWord && reading.Byte(token.End) == end && read.Span(token).SequenceEqual(spelling);

        return read.IsWord(token) && read.IsIn(token, REFUSED_WORDS, out var length) && reading.Byte(token.Offset + length) == end
               && read.Text.AsSpan(token.Offset, length).SequenceEqual(spelling);
    }

    private static string Counts(Dictionary<string, int> counts)
    {
        return string.Join(", ", counts.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key} {pair.Value}"));
    }

    private static string Cut(string text, int length)
    {
        var line = text.ReplaceLineEndings(" ");
        return line.Length > length ? line[..length] : line;
    }

    /// <summary>The tables of the profile's environment, as the tool wrote them.</summary>
    /// <returns>The JSON text.</returns>
    internal static string Tables()
    {
        return RUN.Value.Tables;
    }

    #endregion
}
