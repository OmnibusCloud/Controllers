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
/// pooled processes as the build server's own figures give (<see cref="ProofDegree"/>, each process
/// admitted by the controller's admission), each held to the verdict of the committed list (flips
/// at a budget reported, not counted). The pool's rows are written, and the job that sets the
/// paths and the platforms side by side compares them with the fresh path's, item by item. The
/// rate, the imports, the recycles and the most a pooled process held are printed. The accepted
/// items are then exported as the pool path exports them: each run again alone in a fresh process
/// that writes its module, the run again held to accept it too, and the export to pass the
/// pre-check; what that costs an item is printed. No message kept of any item holds an absolute
/// path, a folder of the machine or the user's name. Then a pooled process is ended from outside
/// in the middle of a part of the set (a fault the test injects): no item is lost, and each has the
/// verdict of the list. Runs on the build server only.
/// </summary>
[TestFixture]
[Category(ProofLeanGoldenTests.CATEGORY)]
[Category(ProofLeanGoldenTests.POOL)]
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
                + $"{Gib(machine.AvailableMemory)} GiB available, commit limit {Gib(machine.CommitLimit)} GiB, {Gib(machine.CommitCharge)} GiB charged, "
                + $"page files may grow by {Gib(machine.PageFileGrowth)} GiB; the degree: {m_degree.Degree} ({m_degree.Reason})");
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
    public void EveryGoldenItemHasTheVerdictOfTheListOnThePoolTest()
    {
        var folder = Path.Combine(ProofLeanData.Work(), "pool-golden");
        var items = ProofLeanGolden.Items(folder).Where(item => item.Item != null).ToList();
        var run = Run(items, folder, null);

        var listDifferences = new List<string>();
        var flips = new List<string>();
        foreach (var (item, row) in items.Zip(run.Rows))
        {
            var got = ProofLeanGolden.Word(row.Result);
            if (got == item.Expected)
                continue;

            if (ProofLeanGolden.IsFlip(item.Expected, got, row.Result, item.Row))
                flips.Add($"{item.Id}: {got} on the {row.Path} path (the list: {item.Expected}), {row.Result.SolutionHeartbeats} heartbeats");
            else
                listDifferences.Add($"{item.Id}: {got} on the {row.Path} path ({row.Ending}, {row.Result.Cause}), expected {item.Expected}; {Shown(row.Result.FirstError)}");
        }

        TestContext.Out.WriteLine($"the pool: {items.Count} items in {run.Seconds:F0} s, {m_degree.Degree} processes: {60.0 * items.Count / Math.Max(1, run.Seconds):F1} items a minute");
        TestContext.Out.WriteLine(run.Stats.Describe());
        TestContext.Out.WriteLine("by verdict and path: " + ProofLeanGolden.Counts(run.Rows.Select(row => $"{ProofLeanGolden.Word(row.Result)}/{row.Path}")));
        TestContext.Out.WriteLine("fresh turns by why: " + ProofLeanGolden.Counts(run.Rows.Where(row => row.Path == ProofPoolPath.Fresh).Select(row => row.Ending.ToString())));
        TestContext.Out.WriteLine($"flips: {flips.Count}");
        flips.ForEach(flip => TestContext.Out.WriteLine("  " + flip));
        TestContext.Out.WriteLine($"differences from the list: {listDifferences.Count}");
        listDifferences.ForEach(difference => TestContext.Out.WriteLine("  " + difference));

        // The pool path's exports: the accepted items run again alone, writing their modules.
        var accepted = items.Zip(run.Rows).Where(pair => pair.Second.Result.Verdict == ProofCheckVerdict.Accepted).Select(pair => pair.First).ToList();
        var chosen = ProofLeanGoldenExports.PoolLimit() > 0 ? accepted.Take(ProofLeanGoldenExports.PoolLimit()).ToList() : accepted;
        var exports = ProofLeanGoldenExports.Again(m_setup, chosen, m_degree.Degree, out var seconds);
        var failed = chosen.Where(item => !exports[item.Id].IsExported)
            .Select(item => $"{item.Id}: {exports[item.Id].Outcome} ({(exports[item.Id].Check is { } again ? ProofLeanGolden.Word(again) : "not run")} again): {exports[item.Id].Reason}").ToList();
        PrintExports(chosen.Count, accepted.Count, exports.Values.ToList(), seconds);
        failed.ForEach(failure => TestContext.Out.WriteLine("  " + failure));

        var messages = items.Zip(run.Rows).Select(pair => (pair.First.Id + " (first error)", pair.Second.Result.FirstError))
            .Concat(exports.Select(pair => (pair.Key + " (export)", pair.Value.Reason)))
            .Concat(exports.Select(pair => (pair.Key + " (first error again)", pair.Value.Check?.FirstError ?? "")));
        var leaks = ProofLeanGoldenExports.Leaks(messages, [m_setup.Root, m_setup.Profile, ProofLeanData.Work(), .. m_setup.SearchPath]);
        TestContext.Out.WriteLine($"messages naming the machine: {leaks.Count}");
        leaks.ForEach(leak => TestContext.Out.WriteLine("  " + leak));

        WriteRows(items, run, exports);
        ProofLeanGolden.Remove(folder);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows.Select(row => row.Index), Is.EqualTo(Enumerable.Range(0, items.Count)), "every item has one row");
            Assert.That(listDifferences, Is.Empty, "every item has the verdict of the list, flips aside");
            Assert.That(run.Stats.Pooled, Is.GreaterThan(items.Count * 9 / 10), "the pool answered for the items, not the fresh path");
            Assert.That(failed, Is.Empty, "every accepted item is accepted again and exported, and the pre-check accepts its export");
            Assert.That(leaks, Is.Empty, "no kept message names the machine");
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
        ProofLeanGolden.Remove(folder);

        var differences = items.Zip(run.Rows)
            .Where(pair => ProofLeanGolden.Word(pair.Second.Result) != pair.First.Expected
                && !ProofLeanGolden.IsFlip(pair.First.Expected, ProofLeanGolden.Word(pair.Second.Result), pair.Second.Result, pair.First.Row))
            .Select(pair => $"{pair.First.Id}: {ProofLeanGolden.Word(pair.Second.Result)} on the {pair.Second.Path} path, {pair.First.Expected} in the list").ToList();
        TestContext.Out.WriteLine($"{items.Count} items in {run.Seconds:F0} s; ended from outside: {progress.Killed}; {run.Stats.Describe()}");
        differences.ForEach(difference => TestContext.Out.WriteLine("  " + difference));

        Assert.Multiple(() =>
        {
            Assert.That(progress.Killed, Is.EqualTo(1), "one pooled process was ended while it held an item");
            Assert.That(run.Rows.Select(row => row.Index), Is.EqualTo(Enumerable.Range(0, items.Count)), "every item has one row");
            Assert.That(progress.Finished.Order(), Is.EqualTo(Enumerable.Range(0, items.Count)), "every item was done once");
            Assert.That(run.Rows.Where(row => row.Path == ProofPoolPath.Fresh).Select(row => row.Ending), Is.EqualTo(new[] { ProofPoolEnding.Exited }),
                "the item the process held, and no other, ran again in a fresh process");
            Assert.That(differences, Is.Empty, "each item has the verdict of the list");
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

    private static void PrintExports(int chosen, int accepted, List<ProofLeanExportResult> exports, double seconds)
    {
        var again = exports.Where(export => export.Check != null).Select(export => export.Check!.Seconds).Order().ToList();
        var whole = exports.Where(export => export.Check != null).Select(export => export.Check!.Seconds + export.Seconds).Order().ToList();
        TestContext.Out.WriteLine($"the pool path's exports: {chosen} of {accepted} accepted items run again alone and exported in {seconds:F0} s; {ProofLeanGoldenExports.Describe(exports)}");
        if (again.Count > 0)
        {
            TestContext.Out.WriteLine($"an item's run again, which writes its module, seconds: median {again[again.Count / 2]:F1}, 90th percentile {again[again.Count * 9 / 10]:F1}, most {again[^1]:F1}");
            TestContext.Out.WriteLine($"an item's export on the pool path in all (its run again and the exporter), seconds: median {whole[whole.Count / 2]:F1}, 90th percentile {whole[whole.Count * 9 / 10]:F1}, most {whole[^1]:F1}");
        }
    }

    private static void WriteRows(List<ProofLeanGoldenItem> items, ProofPoolRun run, IReadOnlyDictionary<string, ProofLeanExportResult> exports)
    {
        if (Environment.GetEnvironmentVariable(ProofLeanData.POOL_ROWS_VARIABLE) is not { Length: > 0 } path)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var writer = new StreamWriter(path, append: false, new UTF8Encoding(false));
        foreach (var (item, row) in items.Zip(run.Rows).OrderBy(pair => pair.First.Id, StringComparer.Ordinal))
        {
            var fields = new Dictionary<string, object?>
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
            };
            var export = exports.GetValueOrDefault(item.Id);
            fields["again_verdict"] = export?.Check == null ? null : ProofLeanGolden.Word(export.Check);
            fields["again_seconds"] = export?.Check == null ? null : Math.Round(export.Check.Seconds, 3);
            ProofLeanGoldenExports.Fields(export, fields);
            writer.Write(JsonSerializer.Serialize(fields));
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
