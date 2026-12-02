using System.Diagnostics;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean.Real;

/// <summary>
/// The golden set on the pool path: the items the language layer takes, run through as many
/// pooled processes as the build server's own figures give (<see cref="ProofDegree"/>), each held
/// to the verdict of the committed list (flips at a budget reported, not counted), and to the
/// fresh path's verdict of the same item in the same run, item by item: any difference between
/// the two paths fails. The rate, the imports, the recycles and the most a pooled process held
/// are printed, with how the counts of heartbeats compare between the paths (never the same:
/// a pooled process has initialised what earlier items touched). Then a pooled process is ended
/// from outside in the middle of a part of the set (a fault the test injects): no item is lost,
/// and each has one verdict, the fresh path's for the item the process held. Runs on the build
/// server only.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[NonParallelizable]
public sealed class ProofPoolGoldenTests
{
    #region Constants

    /// <summary>How many items of the mixed order the test of the fault runs.</summary>
    private const int FAULT_ITEMS = 120;

    /// <summary>At which item sent the test of the fault ends the process that holds it.</summary>
    private const int FAULT_AT = 40;

    /// <summary>How long the figures of the machine are read again while it can run no process.</summary>
    private static readonly TimeSpan SETTLE = TimeSpan.FromMinutes(5);

    #endregion

    #region Fields

    private ProofLeanSetup m_setup = null!;
    private ProofDegreeAnswer m_degree = null!;

    #endregion

    #region SetUp

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        var setup = ProofLeanData.WithPrelude(ProofLeanData.RequireProfile(), out var build);
        Assert.That(build.Built, Is.True, "the controller's Lean module was not built: " + build.Said);
        m_setup = ProofLeanData.RequireRepl(setup);

        // The tests before these ran Lean processes; what they held may take a while to come back
        // (Windows gives commit back as processes are torn down): the figures are read again until
        // the machine runs at least one process, for a while, and every reading is printed with the
        // processes that hold the most.
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var machine = ProofDegreeMachine.Current();
            m_degree = ProofDegree.Of(machine);
            TestContext.Progress.WriteLine($"the build server after {watch.Elapsed.TotalSeconds:F0} s: {machine.Platform}, {machine.Cores} cores, {Gib(machine.TotalMemory)} GiB, "
                + $"{Gib(machine.AvailableMemory)} GiB available, commit limit {Gib(machine.CommitLimit)} GiB, {Gib(machine.CommitCharge)} GiB charged; "
                + $"the degree: {m_degree.Degree} ({m_degree.Reason})");
            if (m_degree.Degree > 0 || watch.Elapsed > SETTLE)
                break;

            TestContext.Progress.WriteLine("the processes that hold the most: " + Holders());
            Thread.Sleep(TimeSpan.FromSeconds(10));
        }

        Assert.That(m_degree.Degree, Is.GreaterThan(0), "the build server can run check: " + m_degree.Reason);
    }

    #endregion

    #region Golden Tests

    [Test]
    public void EveryGoldenItemHasTheSameVerdictOnBothPathsTest()
    {
        var folder = Path.Combine(ProofLeanData.Work(), "pool-golden");
        var items = ProofLeanGolden.Items(folder).Where(item => item.Item != null).ToList();
        var run = Run(items, folder, null);
        var fresh = ProofLeanGolden.Fresh(m_setup);

        var listDifferences = new List<string>();
        var flips = new List<string>();
        var pathDifferences = new List<string>();
        var counted = 0;
        var equal = 0;
        var ratios = new List<double>();
        foreach (var (item, row) in items.Zip(run.Rows))
        {
            var got = ProofLeanGolden.Word(row.Result);
            if (got != item.Expected)
            {
                if (ProofLeanGolden.IsFlip(item.Expected, got, row.Result, item.Row))
                    flips.Add($"{item.Id}: {got} on the {row.Path} path (the list: {item.Expected}), {row.Result.SolutionHeartbeats} heartbeats");
                else
                    listDifferences.Add($"{item.Id}: {got} on the {row.Path} path ({row.Ending}, {row.Result.Cause}), expected {item.Expected}; {Shown(row.Result.FirstError)}");
            }

            var other = fresh.Results[item.Id];
            if (ProofLeanGolden.Word(other) != got)
                pathDifferences.Add($"{item.Id}: {got} on the {row.Path} path, {ProofLeanGolden.Word(other)} fresh");

            if (row.Path == ProofPoolPath.Pool && row.Result.SolutionHeartbeats is long pooled && pooled > 0 && other.SolutionHeartbeats is long alone && alone > 0)
            {
                counted++;
                equal += pooled == alone ? 1 : 0;
                ratios.Add(pooled / (double)alone);
            }
        }

        ratios.Sort();
        TestContext.Out.WriteLine($"the pool: {items.Count} items in {run.Seconds:F0} s, {m_degree.Degree} processes: {60.0 * items.Count / Math.Max(1, run.Seconds):F1} items a minute "
            + $"(fresh: {fresh.Items.Count} items in {fresh.Seconds:F0} s at {ProofLeanData.Degree()} at a time)");
        TestContext.Out.WriteLine(run.Stats.Describe());
        TestContext.Out.WriteLine("by verdict and path: " + ProofLeanGolden.Counts(run.Rows.Select(row => $"{ProofLeanGolden.Word(row.Result)}/{row.Path}")));
        TestContext.Out.WriteLine("fresh turns by why: " + ProofLeanGolden.Counts(run.Rows.Where(row => row.Path == ProofPoolPath.Fresh).Select(row => row.Ending.ToString())));
        if (ratios.Count > 0)
            TestContext.Out.WriteLine($"heartbeats pooled against fresh: the same on {equal} of {counted}; ratio median {ratios[ratios.Count / 2]:F3}, least {ratios[0]:F3}, most {ratios[^1]:F3}");

        TestContext.Out.WriteLine($"flips: {flips.Count}");
        flips.ForEach(flip => TestContext.Out.WriteLine("  " + flip));
        TestContext.Out.WriteLine($"differences from the list: {listDifferences.Count}");
        listDifferences.ForEach(difference => TestContext.Out.WriteLine("  " + difference));
        TestContext.Out.WriteLine($"differences between the paths: {pathDifferences.Count}");
        pathDifferences.ForEach(difference => TestContext.Out.WriteLine("  " + difference));
        WriteRows(items, run);
        ProofLeanGolden.Remove(folder);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows.Select(row => row.Index), Is.EqualTo(Enumerable.Range(0, items.Count)), "every item has one row");
            Assert.That(listDifferences, Is.Empty, "every item has the verdict of the list, flips aside");
            Assert.That(pathDifferences, Is.Empty, "every item has the same verdict on both paths");
            Assert.That(run.Stats.Pooled, Is.GreaterThan(items.Count * 9 / 10), "the pool answered for the items, not the fresh path");
        });
    }

    [Test]
    public void AProcessEndedInTheMiddleOfTheSetLosesNoItemTest()
    {
        var folder = Path.Combine(ProofLeanData.Work(), "pool-fault");

        // Items that end by themselves: an item that needs the watchdog or a cap of its own would run fresh anyway.
        var items = ProofLeanGolden.Items(folder).Where(item => item.Item != null && item.Expected is not ("timeout" or "memout")).Take(FAULT_ITEMS).ToList();
        var progress = new ProofPoolProgressKiller(FAULT_AT);
        var run = Run(items, folder, progress);
        var fresh = ProofLeanGolden.Fresh(m_setup);
        ProofLeanGolden.Remove(folder);

        var differences = items.Zip(run.Rows).Where(pair => ProofLeanGolden.Word(pair.Second.Result) != ProofLeanGolden.Word(fresh.Results[pair.First.Id]))
            .Select(pair => $"{pair.First.Id}: {ProofLeanGolden.Word(pair.Second.Result)} on the {pair.Second.Path} path, {ProofLeanGolden.Word(fresh.Results[pair.First.Id])} fresh").ToList();
        TestContext.Out.WriteLine($"{items.Count} items in {run.Seconds:F0} s; ended from outside: {progress.Killed}; {run.Stats.Describe()}");
        differences.ForEach(difference => TestContext.Out.WriteLine("  " + difference));

        Assert.Multiple(() =>
        {
            Assert.That(progress.Killed, Is.EqualTo(1), "one pooled process was ended while it held an item");
            Assert.That(run.Rows.Select(row => row.Index), Is.EqualTo(Enumerable.Range(0, items.Count)), "every item has one row");
            Assert.That(progress.Finished.Order(), Is.EqualTo(Enumerable.Range(0, items.Count)), "every item was done once");
            Assert.That(run.Rows.Where(row => row.Path == ProofPoolPath.Fresh).Select(row => row.Ending), Is.EqualTo(new[] { ProofPoolEnding.Exited }),
                "the item the process held, and no other, ran again in a fresh process");
            Assert.That(differences, Is.Empty, "each item has the verdict it has on the fresh path");
        });
    }

    #endregion

    #region Tools

    private ProofPoolRun Run(List<ProofLeanGoldenItem> items, string folder, IProofPoolProgress? progress)
    {
        var counter = new ProofPoolProgressLog(progress, items.Count);
        return ProofPool.Run(m_setup, items.Select(item => item.Item!).ToList(), new ProofPoolOptions
        {
            Degree = m_degree.Degree,
            Folder = Path.Combine(folder, "processes"),
            Progress = counter
        });
    }

    private static void WriteRows(List<ProofLeanGoldenItem> items, ProofPoolRun run)
    {
        if (Environment.GetEnvironmentVariable(ProofLeanData.POOL_ROWS_VARIABLE) is not { Length: > 0 } path)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var writer = new StreamWriter(path, append: false, new UTF8Encoding(false));
        foreach (var (item, row) in items.Zip(run.Rows).OrderBy(pair => pair.First.Id, StringComparer.Ordinal))
        {
            writer.Write(JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["id"] = item.Id,
                ["expected"] = item.Expected,
                ["refusal"] = "",
                ["path"] = row.Path == ProofPoolPath.Pool ? "pool" : "fresh",
                ["ending"] = row.Ending.ToString(),
                ["verdict"] = ProofCheckWords.Of(row.Result.Verdict),
                ["execution"] = ProofCheckWords.Of(row.Result.Execution),
                ["cause"] = row.Result.Cause.ToString(),
                ["heartbeats"] = row.Result.SolutionHeartbeats,
                ["challenge_heartbeats"] = row.Result.ChallengeHeartbeats,
                ["value_hash"] = row.Result.ValueHash?.ToString(),
                ["seconds"] = Math.Round(row.Result.Seconds, 3),
                ["private_memory"] = row.Path == ProofPoolPath.Pool ? row.Result.PeakMemory : null
            }));
            writer.Write('\n');
        }
    }

    /// <summary>The six processes of the machine that hold the most memory of their own, by name, in MiB.</summary>
    private static string Holders()
    {
        var holders = new List<(string Name, long Private)>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    holders.Add((process.ProcessName, process.PrivateMemorySize64));
                }
                catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                }
            }
        }

        return string.Join(", ", holders.OrderByDescending(holder => holder.Private).Take(6).Select(holder => $"{holder.Name} {holder.Private >> 20}"));
    }

    private static string Gib(long bytes)
    {
        return (bytes / (double)(1L << 30)).ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string Shown(string message)
    {
        var text = message.ReplaceLineEndings(" ");
        return text.Length > 200 ? text[..200] : text;
    }

    #endregion
}
