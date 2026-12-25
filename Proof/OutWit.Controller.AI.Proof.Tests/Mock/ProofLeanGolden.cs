using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The golden set as the tests of both process paths run it: the items in their mixed order (by
/// the hash of their ids, the same on every platform), each sanitized and assembled by the
/// language layer under its budget, or the layer's refusal; how a result is compared with the
/// committed list (its verdict, or its execution where there is none; a flip at a budget); and the
/// fresh path's run of all of them, each run writing its compiled module and each accepted item
/// exported from it, made once a test run and kept.
/// </summary>
internal static class ProofLeanGolden
{
    #region Constants

    /// <summary>The rule of the items made with an added axiom, which the layer refuses.</summary>
    public const string MADE_AXIOM = "axiom";

    /// <summary>The rule of the items made with a memory cap of their own.</summary>
    public const string MEMOUT_RULE = "memout";

    /// <summary>How the rules of the items made with a budget of their own begin.</summary>
    public const string BUDGET_RULES = "budget_";

    /// <summary>The set's budget, in thousands of heartbeats.</summary>
    public const long BUDGET = 400_000;

    private const string OPEN = "open ";
    private const string TIMEOUT = "timeout";
    private const string MEMOUT = "memout";

    /// <summary>A flip: an item that ends this close to its budget, as a share of it, may land on either side.</summary>
    private const double FLIP_SHARE = 0.001;

    #endregion

    #region Fields

    private static readonly object LOCK = new();
    private static ProofLeanGoldenRun? m_fresh;

    #endregion

    #region Functions

    /// <summary>The committed list, by item id.</summary>
    /// <returns>The rows.</returns>
    public static Dictionary<string, Dictionary<string, string>> Listed()
    {
        return ProofLangData.GoldenList().ToDictionary(row => row["id"], StringComparer.Ordinal);
    }

    /// <summary>
    /// The items in their mixed order, as far as the limit of the run says, each assembled or refused.
    /// </summary>
    /// <param name="folder">The folder each item's own folder is made in, when it runs in a fresh process.</param>
    /// <returns>The items.</returns>
    public static List<ProofLeanGoldenItem> Items(string folder)
    {
        var listed = Listed();
        var order = Texts();
        if (ProofLeanData.Limit() > 0)
            order = order.Take(ProofLeanData.Limit()).ToList();

        // A part of the set, for a job that runs one of several: every n-th item of the mixed order.
        var (part, parts) = ProofLeanData.Shard();
        order = order.Where((_, index) => index % parts == part - 1).ToList();

        return order.Select(item => Prepare(item, listed[Text(item, "id")], folder)).ToList();
    }

    /// <summary>The items' own texts in their mixed order, as the dataset has them.</summary>
    /// <returns>The items.</returns>
    public static List<JsonElement> Texts()
    {
        return [.. File.ReadLines(ProofLangData.RequireGolden()).Select(line => JsonDocument.Parse(line).RootElement.Clone()).OrderBy(item => Sha(Text(item, "id")), StringComparer.Ordinal)];
    }

    /// <summary>An <c>open</c> entry as an item of a package has it: the dataset writes the command.</summary>
    /// <param name="line">The dataset's line.</param>
    /// <returns>The entry.</returns>
    public static string Open(string line)
    {
        return line.StartsWith(OPEN, StringComparison.Ordinal) ? line[OPEN.Length..] : line;
    }

    /// <summary>
    /// The fresh path's run of the golden set, made the first time it is asked for in a test run
    /// and kept: every item in a fresh process, as many at once as the run's degree says.
    /// </summary>
    /// <param name="setup">The profile with the controller's module.</param>
    /// <returns>The run.</returns>
    public static ProofLeanGoldenRun Fresh(ProofLeanSetup setup)
    {
        lock (LOCK)
            return m_fresh ??= RunFresh(setup);
    }

    /// <summary>The word a result is compared with the list by: the verdict, or the execution where there is none.</summary>
    /// <param name="result">The result.</param>
    /// <returns>The word.</returns>
    public static string Word(ProofCheckResult result)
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
    /// <param name="expected">The list's word.</param>
    /// <param name="got">The run's word.</param>
    /// <param name="result">The run's result.</param>
    /// <param name="row">The list's row.</param>
    /// <returns>True when it is a flip.</returns>
    public static bool IsFlip(string expected, string got, ProofCheckResult result, Dictionary<string, string> row)
    {
        var pair = new[] { expected, got };
        if (!pair.Contains(ProofCheckWords.ACCEPTED) || !pair.Contains(ProofCheckWords.BUDGET))
            return false;

        var budget = Budget(row) * 1000.0;
        var count = result.SolutionHeartbeats ?? (long.TryParse(row["heartbeats"], out var listed) ? listed : 0);
        return Math.Abs(count - budget) <= budget * FLIP_SHARE;
    }

    /// <summary>The budget of an item, in thousands of heartbeats: its own for the items made with one, else the set's.</summary>
    /// <param name="row">The list's row.</param>
    /// <returns>The budget.</returns>
    public static long Budget(Dictionary<string, string> row)
    {
        return row["rule"].StartsWith(BUDGET_RULES, StringComparison.Ordinal) ? long.Parse(row["param"]) : BUDGET;
    }

    /// <summary>Counts words, the most frequent first.</summary>
    /// <param name="words">The words.</param>
    /// <returns>The counts, as text.</returns>
    public static string Counts(IEnumerable<string> words)
    {
        return string.Join(", ", words.GroupBy(word => word).OrderByDescending(group => group.Count()).ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{group.Key} {group.Count()}"));
    }

    /// <summary>Removes a folder of the run, when it can.</summary>
    /// <param name="folder">The folder.</param>
    public static void Remove(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    #endregion

    #region Tools

    private static ProofLeanGoldenRun RunFresh(ProofLeanSetup setup)
    {
        var work = Path.Combine(ProofLeanData.Work(), "golden");
        var items = Items(work);
        var results = new ConcurrentDictionary<string, ProofCheckResult>(StringComparer.Ordinal);
        var exports = new ConcurrentDictionary<string, ProofLeanExportResult>(StringComparer.Ordinal);
        var watch = Stopwatch.StartNew();
        var done = 0;
        Parallel.ForEach(items.Where(item => item.Item != null), new ParallelOptions { MaxDegreeOfParallelism = ProofLeanData.Degree() }, item =>
        {
            try
            {
                var result = ProofLeanRun.Check(setup, item.Item!, module: true, admission: ProofLeanData.Admission());
                results[item.Id] = result;
                if (result.Verdict == ProofCheckVerdict.Accepted)
                    exports[item.Id] = ProofCheckExports.Written(setup, item.Item!, result, ProofLeanData.Admission());
            }
            finally
            {
                Remove(item.Item!.Folder);
            }

            var count = Interlocked.Increment(ref done);
            if (count % 50 == 0)
                TestContext.Progress.WriteLine($"fresh: {count} in {watch.Elapsed.TotalSeconds:F0} s");
        });

        return new ProofLeanGoldenRun { Items = items, Results = results, Exports = exports, Seconds = watch.Elapsed.TotalSeconds };
    }

    /// <summary>One item: sanitized and assembled by the layer, or the layer's refusal.</summary>
    private static ProofLeanGoldenItem Prepare(JsonElement item, Dictionary<string, string> row, string folder)
    {
        var id = Text(item, "id");
        var challenge = ProofLangSanitizer.Challenge(Text(item, "challenge"));
        if (!challenge.IsAccepted)
            return new ProofLeanGoldenItem { Id = id, Row = row, Refusal = challenge.Refusal.Code };

        var solution = ProofLangSanitizer.Solution(challenge.Value, Text(item, "solution"));
        if (!solution.IsAccepted)
            return new ProofLeanGoldenItem { Id = id, Row = row, Refusal = solution.Refusal.Code };

        var entries = new List<ProofLangOpen>();
        foreach (var line in item.GetProperty("opens").EnumerateArray().Select(open => open.GetString()!))
        {
            var entry = ProofLangSanitizer.Open(Open(line));
            if (!entry.IsAccepted)
                return new ProofLeanGoldenItem { Id = id, Row = row, Refusal = entry.Refusal.Code };

            entries.Add(entry.Value);
        }

        var header = new ProofLangHeader { Imports = ["Mathlib"], MaxHeartbeats = Budget(row) };
        return new ProofLeanGoldenItem
        {
            Id = id,
            Row = row,
            Challenge = challenge.Value,
            Open = entries,
            Item = new ProofLeanItem
            {
                Folder = Path.Combine(folder, id),
                Assembly = ProofLangAssembler.Assemble(header, solution.Value, entries),
                ImportLines = header.Imports.Count + 1,
                HardCap = ProofLeanData.HardCap(),
                MemoryCap = row["rule"] == MEMOUT_RULE ? long.Parse(row["param"]) << 20 : 0
            }
        };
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
