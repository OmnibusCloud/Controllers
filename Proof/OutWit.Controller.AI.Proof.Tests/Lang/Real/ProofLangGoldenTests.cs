using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang.Real;

/// <summary>
/// The golden set: 646 items of the <c>check</c> mode, taken and derived from a public dataset
/// of competition problems with Lean proofs, each rebuilt to the hashes of the committed list.
/// Every challenge and every solution goes through the sanitizer, every line of opened
/// namespaces is checked as an entry of the item's field <c>open</c>, and every item that passes
/// is assembled. The counts are pinned: a rule that starts to refuse an honest text, or stops
/// refusing a made one, moves them. The texts are not in the repository: the job "texts" of the
/// workflow fetches them, and here a missing file is a failure on the build server and a skip
/// elsewhere.
/// </summary>
[TestFixture]
[Category(CATEGORY)]
public sealed class ProofLangGoldenTests
{
    #region Constants

    /// <summary>The category of the tests that need the golden items.</summary>
    public const string CATEGORY = "Golden";

    private const int ITEMS = 646;
    private const string MADE_AXIOM = "axiom";
    private const string OPEN = "open ";

    /// <summary>The header the items are assembled under: the profile's one import and the budget the dataset's proofs were made under.</summary>
    private static readonly ProofLangHeader HEADER = new() { Imports = ["Mathlib"], MaxHeartbeats = 400_000 };

    /// <summary>
    /// The challenges the sanitizer refuses, by code: none. Two statements hold a <c>let</c> at
    /// their top level; the <c>let</c> owns its sign, and the head ends at the sign behind it.
    /// </summary>
    private static readonly Dictionary<string, int> CHALLENGES_REFUSED = new();

    /// <summary>The solutions accepted: every honest one, the 646 items but the ten made with an added axiom.</summary>
    private const int SOLUTIONS_ACCEPTED = 636;

    /// <summary>The solutions the sanitizer refuses, by code: the ten made with an added axiom, and no honest one.</summary>
    private static readonly Dictionary<string, int> SOLUTIONS_REFUSED = new() { [ProofRefusalCodes.COMMAND_NOT_ALLOWED] = 10 };

    /// <summary>The lines of opened namespaces that are no entry of the field <c>open</c>, by code: none.</summary>
    private static readonly Dictionary<string, int> OPENS_REFUSED = new();

    /// <summary>The options the solutions set with <c>set_option</c>, by name: none.</summary>
    private static readonly Dictionary<string, long> OPTIONS = new();

    /// <summary>The characters no text may hold, as the challenges and solutions hold them: none.</summary>
    private static readonly Dictionary<string, long> CHARACTERS = new();

    /// <summary>The forms of the lines of opened namespaces: names, <c>scoped</c> and names, a namespace and names in parentheses.</summary>
    private static readonly Dictionary<string, int> OPEN_FORMS = new() { ["names"] = 0, ["scoped"] = 0, ["parentheses"] = 0 };

    #endregion

    #region Golden Tests

    [Test]
    public void EveryGoldenItemIsSanitizedAndAssembledTest()
    {
        var listed = ProofLangData.GoldenList().ToDictionary(row => row["id"], StringComparer.Ordinal);
        var challenges = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var solutions = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var opens = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var options = new Dictionary<string, long>(StringComparer.Ordinal);
        var characters = new Dictionary<string, long>(StringComparer.Ordinal);
        var forms = new Dictionary<string, int>(StringComparer.Ordinal);
        var (items, declarations, bodies, assembled, longest) = (0, 0, 0, 0, 0);
        var watch = Stopwatch.StartNew();

        foreach (var line in File.ReadLines(ProofLangData.RequireGolden()))
        {
            using var item = JsonDocument.Parse(line);
            var id = Text(item, "id");
            var row = listed[id];
            items++;
            Assert.That(Sha256(Text(item, "challenge")), Is.EqualTo(row["challenge_sha256"]), $"{id}: the challenge is the text of the list");
            Assert.That(Sha256(Text(item, "solution")), Is.EqualTo(row["solution_sha256"]), $"{id}: the solution is the text of the list");
            Count(Text(item, "challenge"), null, characters);
            Count(Text(item, "solution"), options, characters);

            var challenge = ProofLangSanitizer.Challenge(Text(item, "challenge"));
            ProofLangRuns.Hold(challenge.Refusal, Text(item, "challenge"));
            if (!challenge.IsAccepted)
            {
                Note(challenges, challenge.Refusal, id);
                continue;
            }

            Assert.That(challenge.Value.Name, Is.EqualTo(Text(item, "name")), $"{id}: the theorem's name");
            var solution = ProofLangSanitizer.Solution(challenge.Value, Text(item, "solution"));
            ProofLangRuns.Hold(solution.Refusal, Text(item, "solution"));
            if (!solution.IsAccepted)
            {
                Note(solutions, solution.Refusal, id);
                continue;
            }

            declarations += solution.Value.IsDeclaration ? 1 : 0;
            bodies += solution.Value.IsDeclaration ? 0 : 1;
            if (Entries(item, forms, out var refusal) is not { } entries)
            {
                Note(opens, refusal!, id);
                continue;
            }

            var text = ProofLangAssembler.Assemble(HEADER, solution.Value, entries);
            assembled++;
            longest = Math.Max(longest, text.Text.Length);
            Assert.That(text.Challenge.Lines, Is.EqualTo(Lines(challenge.Value.Text)), $"{id}: the lines of the challenge");
            Assert.That(text.Solution.Lines, Is.EqualTo(Lines(solution.Value.Text)), $"{id}: the lines of the solution");
            Assert.That(text.Header.Last, Is.EqualTo(3 + entries.Count), $"{id}: one line an entry");
        }

        watch.Stop();
        TestContext.Out.WriteLine($"{items} items in {watch.ElapsedMilliseconds} ms: {declarations} solutions accepted as declarations, {bodies} as bodies; {assembled} assembled, the longest text {longest} characters");
        Print("challenges refused", challenges);
        Print("solutions refused", solutions);
        Print("lines of opened namespaces refused as an entry", opens);
        TestContext.Out.WriteLine($"lines of opened namespaces by form: {string.Join(", ", forms.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key} {pair.Value}"))}");
        TestContext.Out.WriteLine($"options set by the solutions: {options.Count} ({string.Join(", ", options.Select(pair => $"{pair.Key} {pair.Value}"))})");
        TestContext.Out.WriteLine($"characters no text may hold: {characters.Count} ({string.Join(", ", characters.Select(pair => $"{pair.Key} {pair.Value}"))})");

        Assert.Multiple(() =>
        {
            Assert.That(items, Is.EqualTo(ITEMS).And.EqualTo(listed.Count), "every item of the list was read");
            Assert.That(Counts(challenges), Is.EquivalentTo(CHALLENGES_REFUSED), "the challenges refused, by code");
            Assert.That(declarations + bodies, Is.EqualTo(SOLUTIONS_ACCEPTED), "the solutions accepted");
            Assert.That(Counts(solutions), Is.EquivalentTo(SOLUTIONS_REFUSED), "the solutions refused, by code");
            Assert.That(solutions.Values.SelectMany(ids => ids), Is.EquivalentTo(listed.Values.Where(row => row["rule"] == MADE_AXIOM).Select(row => row["id"])),
                "the solutions refused are the ones made with an added axiom");
            Assert.That(Counts(opens), Is.EquivalentTo(OPENS_REFUSED), "the lines of opened namespaces refused as an entry");
            Assert.That(forms.Where(pair => pair.Value > 0).Select(pair => pair.Key), Is.EquivalentTo(OPEN_FORMS.Keys), "every form an honest item needs is there");
            Assert.That(options, Is.EquivalentTo(OPTIONS), "the options the solutions set");
            Assert.That(characters, Is.EquivalentTo(CHARACTERS), "the characters no text may hold");
            Assert.That(assembled, Is.EqualTo(ITEMS - challenges.Values.Sum(ids => ids.Count) - solutions.Values.Sum(ids => ids.Count) - opens.Values.Sum(ids => ids.Count)), "everything that passed was assembled");
        });
    }

    #endregion

    #region Tools

    private static string Text(JsonDocument item, string field)
    {
        return item.RootElement.GetProperty(field).GetString()!;
    }

    private static string Sha256(string text)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    private static int Lines(string text)
    {
        return text.AsSpan().Count('\n') + (text.EndsWith('\n') ? 0 : 1);
    }

    /// <summary>
    /// The entries of the item's field <c>open</c>: what stands behind <c>open</c> on each of
    /// the dataset's lines, each checked as an entry. Null when a line is refused; its refusal
    /// is given then. The form of each line is counted.
    /// </summary>
    private static List<ProofLangOpen>? Entries(JsonDocument item, Dictionary<string, int> forms, out ProofRefusalData? refusal)
    {
        var entries = new List<ProofLangOpen>();
        refusal = null;
        foreach (var line in item.RootElement.GetProperty("opens").EnumerateArray().Select(open => open.GetString()!))
        {
            var entry = ProofLangSanitizer.Open(line.StartsWith(OPEN, StringComparison.Ordinal) ? line[OPEN.Length..] : line);
            if (!entry.IsAccepted)
            {
                refusal = entry.Refusal;
                return null;
            }

            var form = entry.Value.Text.StartsWith("scoped ", StringComparison.Ordinal) ? "scoped"
                : entry.Value.Text.Contains('(') ? "parentheses"
                : entry.Value.Text.Contains(" hiding ", StringComparison.Ordinal) ? "hiding"
                : "names";
            forms[form] = forms.GetValueOrDefault(form) + 1;
            entries.Add(entry.Value);
        }

        return entries;
    }

    /// <summary>Counts the options a text sets (when a count is given) and the characters no text may hold.</summary>
    private static void Count(string text, Dictionary<string, long>? options, Dictionary<string, long> characters)
    {
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value is not ('\n' or '\r') && ProofExportText.IsHidden(rune.Value))
                characters[$"U+{rune.Value:X4}"] = characters.GetValueOrDefault($"U+{rune.Value:X4}") + 1;
        }

        if (options == null)
            return;

        var read = ProofLangLexer.Read(text);
        for (var at = 0; at + 1 < read.Code.Length; at++)
        {
            if (read.IsWord(read.CodeToken(at), "set_option") && read.CodeToken(at + 1).Kind == ProofLangTokenKind.Name)
            {
                var name = read.Span(read.CodeToken(at + 1)).ToString();
                options[name] = options.GetValueOrDefault(name) + 1;
            }
        }
    }

    private static void Note(SortedDictionary<string, List<string>> refused, ProofRefusalData refusal, string id)
    {
        if (!refused.TryGetValue(refusal.Code, out var ids))
            refused[refusal.Code] = ids = [];

        ids.Add(id);
        TestContext.Out.WriteLine($"  {id}: {refusal.Code} at line {refusal.Line}, {ProofLangRuns.Shown(refusal.Construct)}");
    }

    private static Dictionary<string, int> Counts(SortedDictionary<string, List<string>> refused)
    {
        return refused.ToDictionary(pair => pair.Key, pair => pair.Value.Count);
    }

    private static void Print(string what, SortedDictionary<string, List<string>> refused)
    {
        TestContext.Out.WriteLine($"{what}: {refused.Values.Sum(ids => ids.Count)}");
        foreach (var (code, ids) in refused)
            TestContext.Out.WriteLine($"  {code}: {ids.Count}: {string.Join(", ", ids)}");
    }

    #endregion
}
