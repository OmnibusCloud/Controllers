using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// The golden set through Lean: the 646 items of the <c>check</c> mode, each sanitized and
/// assembled by the language layer and run by the controller's own code (a fresh Lean process of
/// the profile, the controller's module built for the toolchain, the verdict read from what Lean
/// said), held to the verdict the committed list states. The ten items made with an added axiom
/// are refused by the layer and never reach Lean. A difference fails the test, except a flip: an
/// item whose solution ends within a hair of its budget may land on either side of it, which is
/// reported and not counted. The counts by verdict and by execution, the time and the class of
/// the first errors are printed, and a row of every item is written for the comparison of the
/// platforms. Runs on the build server only, where <c>Lean/Real/get.sh</c> put the profile.
/// </summary>
[TestFixture]
[Category(CATEGORY)]
[NonParallelizable]
public sealed class ProofLeanGoldenTests
{
    #region Constants

    /// <summary>The category of the tests that run Lean.</summary>
    public const string CATEGORY = "Lean";

    private const int ITEMS = 646;
    private const long BUDGET = 400_000;
    private const string MADE_AXIOM = "axiom";
    private const string OPEN = "open ";
    private const string TIMEOUT = "timeout";
    private const string MEMOUT = "memout";
    private const string MEMOUT_RULE = "memout";
    private const string BUDGET_RULES = "budget_";

    /// <summary>The hard cap of a golden item: well above the heaviest proof of the set on the slowest platform of the build server.</summary>
    private static readonly TimeSpan HARD_CAP = TimeSpan.FromSeconds(120);

    /// <summary>A flip: an item that ends this close to its budget, as a share of it, may land on either side.</summary>
    private const double FLIP_SHARE = 0.001;

    /// <summary>
    /// The items the assembled text gives another verdict than the list, with the verdict it
    /// gives. The list was made with the challenge elaborated under the set's budget and the
    /// solution under the item's own; the assembler writes one budget before anything of the item,
    /// so an item made with a budget below what its statement takes to elaborate is a challenge
    /// that does not elaborate under the job's budget.
    /// </summary>
    private static readonly Dictionary<string, string> BY_THE_ASSEMBLY = new(StringComparer.Ordinal)
    {
        ["made-budget_low-h-dd609a30-4b81"] = ProofCheckWords.CHALLENGE_ERROR
    };

    #endregion

    #region Fields

    private ProofLeanSetup m_setup = null!;
    private ProofLeanPreludeBuild m_build = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        var profile = ProofLeanData.RequireProfile();
        m_setup = ProofLeanData.WithPrelude(profile, out var build);
        m_build = build;
        TestContext.Progress.WriteLine($"the controller's module: built {build.Built} in {build.Seconds:F1} s, SHA-256 {build.Sha256}");
        Assert.That(build.Built, Is.True, "the controller's Lean module was not built: " + build.Said);
    }

    #endregion

    #region Golden Tests

    [Test]
    public void EveryGoldenItemHasTheVerdictOfTheListTest()
    {
        var listed = ProofLangData.GoldenList().ToDictionary(row => row["id"], StringComparer.Ordinal);
        var texts = File.ReadLines(ProofLangData.RequireGolden()).Select(line => JsonDocument.Parse(line).RootElement.Clone()).ToList();
        var order = texts.OrderBy(item => Sha(Text(item, "id")), StringComparer.Ordinal).ToList();
        if (ProofLeanData.Limit() > 0)
            order = order.Take(ProofLeanData.Limit()).ToList();

        var rows = new ConcurrentDictionary<string, (string Expected, ProofCheckResult? Result, string Refusal)>(StringComparer.Ordinal);
        var work = Path.Combine(ProofLeanData.Work(), "golden");
        var watch = Stopwatch.StartNew();
        var done = 0;
        Parallel.ForEach(order, new ParallelOptions { MaxDegreeOfParallelism = ProofLeanData.Degree() }, item =>
        {
            var id = Text(item, "id");
            var row = listed[id];
            var (result, refusal) = Run(item, row, Path.Combine(work, id));
            rows[id] = (row["expect"], result, refusal);
            var count = Interlocked.Increment(ref done);
            if (count % 50 == 0)
                TestContext.Progress.WriteLine($"{count} of {order.Count} in {watch.Elapsed.TotalSeconds:F0} s");
        });
        watch.Stop();

        var differences = new List<string>();
        var flips = new List<string>();
        var refused = new List<string>();
        foreach (var (id, (expected, result, refusal)) in rows.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (result == null)
            {
                refused.Add(id);
                if (listed[id]["rule"] != MADE_AXIOM)
                    differences.Add($"{id}: refused by the layer ({refusal}), expected {expected}");
                continue;
            }

            var got = Word(result);
            if (BY_THE_ASSEMBLY.TryGetValue(id, out var assembled))
            {
                TestContext.Out.WriteLine($"{id}: {got} (the list: {expected}; the assembled text: {assembled}): {Shown(result.FirstError)}");
                if (got != assembled)
                    differences.Add($"{id}: {got}, expected {assembled} by the assembly");

                continue;
            }

            if (got == expected)
                continue;

            if (IsFlip(expected, got, result, listed[id]))
                flips.Add($"{id}: {got} (the list: {expected}), {result.SolutionHeartbeats} heartbeats against a budget of {Budget(listed[id])} thousand");
            else
                differences.Add($"{id}: {got} ({ProofCheckWords.Of(result.Execution)}, {result.Cause}), expected {expected}; first error: {Shown(result.FirstError)}");
        }

        TestContext.Out.WriteLine($"the controller's module: built in {m_build.Seconds:F1} s, {new FileInfo(m_build.Compiled).Length} bytes, SHA-256 {m_build.Sha256}");
        Print(rows, watch.Elapsed, order.Count);
        TestContext.Out.WriteLine($"refused by the layer: {refused.Count} ({string.Join(", ", refused)})");
        TestContext.Out.WriteLine($"flips: {flips.Count}");
        flips.ForEach(flip => TestContext.Out.WriteLine("  " + flip));
        TestContext.Out.WriteLine($"differences: {differences.Count}");
        differences.ForEach(difference => TestContext.Out.WriteLine("  " + difference));
        WriteRows(rows);

        Assert.Multiple(() =>
        {
            if (ProofLeanData.Limit() == 0)
                Assert.That(rows, Has.Count.EqualTo(ITEMS).And.Count.EqualTo(listed.Count), "every item of the list was run");

            Assert.That(refused, Is.EquivalentTo(order.Select(item => Text(item, "id")).Where(id => listed[id]["rule"] == MADE_AXIOM)), "the layer refuses the items made with an added axiom, and no other");
            Assert.That(differences, Is.Empty, "every item has the verdict of the list, flips aside");
        });
    }

    #endregion

    #region Tools

    /// <summary>One item: sanitized and assembled by the layer, then run; or the layer's refusal.</summary>
    private (ProofCheckResult? Result, string Refusal) Run(JsonElement item, Dictionary<string, string> row, string folder)
    {
        var challenge = ProofLangSanitizer.Challenge(Text(item, "challenge"));
        if (!challenge.IsAccepted)
            return (null, challenge.Refusal.Code);

        var solution = ProofLangSanitizer.Solution(challenge.Value, Text(item, "solution"));
        if (!solution.IsAccepted)
            return (null, solution.Refusal.Code);

        var entries = new List<ProofLangOpen>();
        foreach (var line in item.GetProperty("opens").EnumerateArray().Select(open => open.GetString()!))
        {
            var entry = ProofLangSanitizer.Open(line.StartsWith(OPEN, StringComparison.Ordinal) ? line[OPEN.Length..] : line);
            if (!entry.IsAccepted)
                return (null, entry.Refusal.Code);

            entries.Add(entry.Value);
        }

        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = Budget(row) };
        var lean = new ProofLeanItem
        {
            Folder = folder,
            Assembly = ProofLangAssembler.Assemble(header, solution.Value, entries),
            ImportLines = header.Imports.Count + 1,
            HardCap = HARD_CAP,
            MemoryCap = row["rule"] == MEMOUT_RULE ? long.Parse(row["param"]) << 20 : 0
        };

        try
        {
            return (ProofLeanRun.Check(m_setup, lean), "");
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    /// <summary>The budget of an item, in thousands of heartbeats: its own for the items made with one, else the set's.</summary>
    private static long Budget(Dictionary<string, string> row)
    {
        return row["rule"].StartsWith(BUDGET_RULES, StringComparison.Ordinal) ? long.Parse(row["param"]) : BUDGET;
    }

    /// <summary>The word a result is compared with the list by: the verdict, or the execution where there is none.</summary>
    private static string Word(ProofCheckResult result)
    {
        return result.Execution switch
        {
            ProofCheckExecution.Completed => ProofCheckWords.Of(result.Verdict),
            ProofCheckExecution.Timeout => TIMEOUT,
            ProofCheckExecution.MemoryCap => MEMOUT,
            _ => ProofCheckWords.Of(result.Execution)
        };
    }

    /// <summary>Whether a difference is a flip: accepted and budget the other way round, the count within a hair of the budget.</summary>
    private static bool IsFlip(string expected, string got, ProofCheckResult result, Dictionary<string, string> row)
    {
        var pair = new[] { expected, got };
        if (!pair.Contains(ProofCheckWords.ACCEPTED) || !pair.Contains(ProofCheckWords.BUDGET))
            return false;

        var budget = Budget(row) * 1000.0;
        var count = result.SolutionHeartbeats ?? (long.TryParse(row["heartbeats"], out var listed) ? listed : 0);
        return Math.Abs(count - budget) <= budget * FLIP_SHARE;
    }

    private static void Print(ConcurrentDictionary<string, (string Expected, ProofCheckResult? Result, string Refusal)> rows, TimeSpan time, int count)
    {
        var results = rows.Values.Where(row => row.Result != null).Select(row => row.Result!).ToList();
        TestContext.Out.WriteLine($"{count} items in {time.TotalSeconds:F0} s, {ProofLeanData.Degree()} at a time: {60.0 * count / Math.Max(1, time.TotalSeconds):F1} items a minute");
        TestContext.Out.WriteLine("by verdict: " + Counts(results.Select(result => ProofCheckWords.Of(result.Verdict))));
        TestContext.Out.WriteLine("by execution: " + Counts(results.Select(result => ProofCheckWords.Of(result.Execution))));
        TestContext.Out.WriteLine("by cause: " + Counts(results.Where(result => result.Cause != ProofCheckCause.None).Select(result => result.Cause.ToString())));
        TestContext.Out.WriteLine("refused axioms by class: " + Counts(results.Where(result => result.Verdict == ProofCheckVerdict.AxiomsRefused).Select(result => ProofCheckWords.Of(result.AxiomClass))));
        TestContext.Out.WriteLine("first errors by class (rejected): " + Counts(results.Where(result => result.Verdict == ProofCheckVerdict.Rejected).Select(result => ProofCheckWords.Of(result.ErrorKind))));
        TestContext.Out.WriteLine("first errors by class (challenge_error): " + Counts(results.Where(result => result.Verdict == ProofCheckVerdict.ChallengeError).Select(result => ProofCheckWords.Of(result.ErrorKind))));
        TestContext.Out.WriteLine("the openings of the first errors of the class other: " + Counts(results.Where(result => result.ErrorKind == ProofCheckErrorKind.Other).Select(result => Opening(result.FirstError))));

        var seconds = results.Select(result => result.Seconds).Order().ToList();
        var peaks = results.Select(result => result.PeakMemory).Order().ToList();
        if (seconds.Count > 0)
        {
            TestContext.Out.WriteLine($"seconds a process: median {seconds[seconds.Count / 2]:F1}, 90th percentile {seconds[seconds.Count * 9 / 10]:F1}, most {seconds[^1]:F1}");
            TestContext.Out.WriteLine($"peak memory a process tree, MiB: median {peaks[peaks.Count / 2] >> 20}, most {peaks[^1] >> 20}");
        }

        var lean = results.Select(result => result.Lean).Where(version => version.Length > 0).Distinct().ToList();
        TestContext.Out.WriteLine("Lean as the reports state it: " + string.Join(", ", lean));
    }

    private static void WriteRows(ConcurrentDictionary<string, (string Expected, ProofCheckResult? Result, string Refusal)> rows)
    {
        if (Environment.GetEnvironmentVariable(ProofLeanData.ROWS_VARIABLE) is not { Length: > 0 } path)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var writer = new StreamWriter(path, append: false, new UTF8Encoding(false));
        foreach (var (id, (expected, result, refusal)) in rows.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            writer.Write(JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["id"] = id,
                ["expected"] = expected,
                ["refusal"] = refusal,
                ["verdict"] = result == null ? null : ProofCheckWords.Of(result.Verdict),
                ["execution"] = result == null ? null : ProofCheckWords.Of(result.Execution),
                ["cause"] = result?.Cause.ToString(),
                ["axiom_class"] = result == null ? null : ProofCheckWords.Of(result.AxiomClass),
                ["error_kind"] = result == null ? null : ProofCheckWords.Of(result.ErrorKind),
                ["heartbeats"] = result?.SolutionHeartbeats,
                ["challenge_heartbeats"] = result?.ChallengeHeartbeats,
                ["value_hash"] = result?.ValueHash?.ToString(),
                ["seconds"] = result == null ? null : Math.Round(result.Seconds, 3),
                ["peak_memory"] = result?.PeakMemory
            }));
            writer.Write('\n');
        }
    }

    private static string Counts(IEnumerable<string> words)
    {
        return string.Join(", ", words.GroupBy(word => word).OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{group.Key} {group.Count()}"));
    }

    private static string Opening(string message)
    {
        var line = message.Split('\n')[0];
        return line.Length > 48 ? line[..48] : line;
    }

    private static string Shown(string message)
    {
        var text = message.ReplaceLineEndings(" ");
        return text.Length > 200 ? text[..200] : text;
    }

    private static string Text(JsonElement item, string field)
    {
        return item.GetProperty(field).GetString()!;
    }

    private static string Sha(string text)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    #endregion
}
