using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang.Real;

/// <summary>
/// The golden set: 646 items of the <c>check</c> mode, taken and derived from a public dataset
/// of competition problems with Lean proofs, each rebuilt to the hashes of the committed list.
/// Every challenge and every solution goes through the sanitizer, and every item that passes is
/// assembled. The counts are pinned: a rule that starts to refuse an honest text, or stops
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

    /// <summary>The challenges the sanitizer refuses, by code. None is expected: every statement of the set is one theorem that ends with sorry.</summary>
    private static readonly Dictionary<string, int> CHALLENGES_REFUSED = new();

    /// <summary>The solutions the sanitizer refuses, by code: the ten made with an added axiom, and no other.</summary>
    private static readonly Dictionary<string, int> SOLUTIONS_REFUSED = new() { [ProofRefusalCodes.COMMAND_NOT_ALLOWED] = 10 };

    /// <summary>The items whose lines of opened namespaces are no plain names, and so are no item's field <c>open</c>.</summary>
    private const int OPENS_REFUSED = 0;

    #endregion

    #region Golden Tests

    [Test]
    public void EveryGoldenItemIsSanitizedAndAssembledTest()
    {
        var listed = ProofLangData.GoldenList().ToDictionary(row => row["id"], StringComparer.Ordinal);
        var challenges = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var solutions = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var opens = new List<string>();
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
            if (Names(item) is not { } names)
            {
                opens.Add(id);
                continue;
            }

            var text = ProofLangAssembler.Assemble(HEADER, solution.Value, names);
            assembled++;
            longest = Math.Max(longest, text.Text.Length);
            Assert.That(text.Challenge.Lines, Is.EqualTo(Lines(challenge.Value.Text)), $"{id}: the lines of the challenge");
            Assert.That(text.Solution.Lines, Is.EqualTo(Lines(solution.Value.Text)), $"{id}: the lines of the solution");
        }

        watch.Stop();
        TestContext.Out.WriteLine($"{items} items in {watch.ElapsedMilliseconds} ms: {declarations} solutions accepted as declarations, {bodies} as bodies; {assembled} assembled, the longest text {longest} characters");
        Print("challenges refused", challenges);
        Print("solutions refused", solutions);
        TestContext.Out.WriteLine($"items whose opened namespaces are no plain names: {opens.Count}{(opens.Count > 0 ? ": " + string.Join(", ", opens) : "")}");

        Assert.Multiple(() =>
        {
            Assert.That(items, Is.EqualTo(ITEMS).And.EqualTo(listed.Count), "every item of the list was read");
            Assert.That(Counts(challenges), Is.EqualTo(CHALLENGES_REFUSED), "the challenges refused, by code");
            Assert.That(Counts(solutions), Is.EqualTo(SOLUTIONS_REFUSED), "the solutions refused, by code");
            Assert.That(solutions.Values.SelectMany(ids => ids), Is.EquivalentTo(listed.Values.Where(row => row["rule"] == MADE_AXIOM).Select(row => row["id"])), "the solutions refused are the ones made with an added axiom");
            Assert.That(opens, Has.Count.EqualTo(OPENS_REFUSED));
            Assert.That(assembled, Is.EqualTo(ITEMS - challenges.Values.Sum(ids => ids.Count) - solutions.Values.Sum(ids => ids.Count) - opens.Count), "everything that passed was assembled");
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
    /// The namespaces an item opens, as its field <c>open</c> would name them: the names behind
    /// <c>open</c> on each of the dataset's lines, each checked as a name. Null when a line is
    /// not a list of plain names (it opens with <c>scoped</c>, hides or renames).
    /// </summary>
    private static List<ProofLangName>? Names(JsonDocument item)
    {
        var names = new List<ProofLangName>();
        foreach (var line in item.RootElement.GetProperty("opens").EnumerateArray().Select(open => open.GetString()!))
        {
            if (!line.StartsWith(OPEN, StringComparison.Ordinal))
                return null;

            foreach (var word in line[OPEN.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var name = ProofLangSanitizer.Name(word);
                if (!name.IsAccepted)
                {
                    TestContext.Out.WriteLine($"  a line of opened namespaces that is no list of names, at {ProofLangRuns.Shown(name.Refusal.Construct)}: {name.Refusal.Code}");
                    return null;
                }

                names.Add(name.Value);
            }
        }

        return names;
    }

    private static void Note(SortedDictionary<string, List<string>> refused, OutWit.Controller.AI.Proof.Model.ProofRefusalData refusal, string id)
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
