using System.Collections.Concurrent;
using System.Diagnostics;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Pool;

/// <summary>
/// The pool when a pooled process fails, without Lean (the stand-in of <see cref="ProofPoolFake"/>):
/// a crash, the watchdog, the memory cap, an answer that cannot be read, an error of the loop's
/// own, an answer without a result, an end from outside: the item the process held runs again
/// once in a fresh process (under the pool's memory cap), the process is replaced, the run goes
/// on, and every item has exactly one row. A failed import sends the items to the fresh path, also one
/// the loop says nothing of; a cancel ends every process and leaves no item without a row.
/// </summary>
[TestFixture]
public sealed class ProofPoolFaultTests
{
    #region Constants

    private const long MEMORY_CAP = 256L << 20;

    #endregion

    #region Fields

    private string m_folder = null!;
    private ProofLeanSetup m_setup = null!;
    private ConcurrentDictionary<string, long> m_fresh = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = Path.Combine(Path.GetTempPath(), "proof-pool-fault-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(m_folder);
        m_setup = ProofPoolFake.RequireSetup(m_folder);
        m_fresh = new ConcurrentDictionary<string, long>(StringComparer.Ordinal);
    }

    [TearDown]
    public void TearDown()
    {
        try
        {
            Directory.Delete(m_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    #endregion

    #region Ending Tests

    [TestCase("crash", nameof(ProofPoolEnding.Exited))]
    [TestCase("garbage", nameof(ProofPoolEnding.Unreadable))]
    [TestCase("refuse", nameof(ProofPoolEnding.Refused))]
    [TestCase("noreport", nameof(ProofPoolEnding.Undetermined))]
    [TestCase("twice", nameof(ProofPoolEnding.Undetermined))]
    public void AFailedTurnRunsTheItemAgainInAFreshProcessTest(string words, string endingName)
    {
        var ending = Enum.Parse<ProofPoolEnding>(endingName);
        var items = new[]
        {
            ProofPoolFake.Item("wit_fault_before", "", m_folder),
            ProofPoolFake.Item("wit_fault_item", words, m_folder),
            ProofPoolFake.Item("wit_fault_after", "", m_folder),
            ProofPoolFake.Item("wit_fault_last", "", m_folder)
        };

        var run = Run(items);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows[1].Ending, Is.EqualTo(ending));
            Assert.That(run.Rows[1].Path, Is.EqualTo(ProofPoolPath.Fresh));
            Assert.That(run.Rows[1].Result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted), "the fresh path's result");
            Assert.That(new[] { run.Rows[0], run.Rows[2], run.Rows[3] }.Select(row => row.Path), Is.All.EqualTo(ProofPoolPath.Pool));
            Assert.That(m_fresh.Keys, Is.EquivalentTo(new[] { "wit_fault_item" }), "the item ran fresh once, and no other");
            Assert.That(run.Stats.Processes, Is.EqualTo(2), "the process was replaced");
        });
    }

    [Test]
    public void TheWatchdogEndsAProcessThatDoesNotAnswerTest()
    {
        var hung = ProofPoolFake.Item("wit_fault_hang", "hang", m_folder);
        var item = new ProofLeanItem { Folder = hung.Folder, Assembly = hung.Assembly, ImportLines = hung.ImportLines, HardCap = TimeSpan.FromSeconds(1) };
        var watch = Stopwatch.StartNew();

        var run = Run([item, ProofPoolFake.Item("wit_fault_next", "", m_folder)]);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows[0].Ending, Is.EqualTo(ProofPoolEnding.TimedOut));
            Assert.That(run.Rows[0].Path, Is.EqualTo(ProofPoolPath.Fresh));
            Assert.That(run.Rows[1].Path, Is.EqualTo(ProofPoolPath.Pool));
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(40)), "the hard cap and five seconds, not the stand-in's hour");
        });
    }

    [Test]
    public void AnImportThatOutlastsTheHardCapOfTheItemsIsNotTheirsTest()
    {
        // The import takes eight seconds, the items have one and the five: what it took is counted to neither of them.
        var hardCap = TimeSpan.FromSeconds(1);
        var items = new[]
        {
            ProofPoolFake.Item("wit_fault_slow_quick", "", m_folder, ["FakeSlow"], hardCap),
            ProofPoolFake.Item("wit_fault_slow_hang", "hang", m_folder, ["FakeSlow"], hardCap)
        };
        var watch = Stopwatch.StartNew();

        var run = Run(items);

        Assert.Multiple(() =>
        {
            Assert.That(run.Stats.ImportSeconds.Single(), Is.GreaterThan(items[0].WallCap.TotalSeconds));
            Assert.That((run.Rows[0].Path, run.Rows[0].Result.Verdict), Is.EqualTo((ProofPoolPath.Pool, ProofCheckVerdict.Accepted)), "the first item has its verdict from the process");
            Assert.That(run.Rows[0].Result.Seconds, Is.LessThan(items[0].WallCap.TotalSeconds), "and its own seconds");
            Assert.That(run.Rows[1].Ending, Is.EqualTo(ProofPoolEnding.TimedOut), "the second is ended by its own cap");
            Assert.That(watch.Elapsed, Is.GreaterThan(TimeSpan.FromSeconds(8) + items[1].WallCap).And.LessThan(TimeSpan.FromSeconds(60)), "counted from when it was asked");
        });
    }

    [Test]
    public void TheMemoryCapEndsAProcessAndHoldsTheFreshRunTest()
    {
        var run = Run([ProofPoolFake.Item("wit_fault_hold", "hold 600", m_folder), ProofPoolFake.Item("wit_fault_light", "", m_folder)], memoryCap: MEMORY_CAP);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows[0].Ending, Is.EqualTo(ProofPoolEnding.MemoryCapped));
            Assert.That(run.Rows[0].Path, Is.EqualTo(ProofPoolPath.Fresh));
            Assert.That(m_fresh["wit_fault_hold"], Is.EqualTo(MEMORY_CAP), "the fresh run is held to the pool's cap");
            Assert.That(run.Rows[1].Path, Is.EqualTo(ProofPoolPath.Pool));
        });
    }

    [Test]
    public void AnItemWithItsOwnMemoryCapRunsFreshTest()
    {
        var own = ProofPoolFake.Item("wit_fault_own", "", m_folder);
        var item = new ProofLeanItem { Folder = own.Folder, Assembly = own.Assembly, ImportLines = own.ImportLines, MemoryCap = 1L << 30 };

        var run = Run([item], memoryCap: MEMORY_CAP);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows[0].Ending, Is.EqualTo(ProofPoolEnding.OwnMemoryCap));
            Assert.That(m_fresh["wit_fault_own"], Is.EqualTo(1L << 30), "its own cap, not the pool's");
            Assert.That(run.Stats.Processes, Is.Zero);
        });
    }

    #endregion

    #region Run Tests

    [Test]
    public void AProcessEndedFromOutsideLosesNoItemTest()
    {
        var items = Enumerable.Range(0, 8).Select(index => ProofPoolFake.Item($"wit_fault_kill_{index}", "sleep 300", m_folder)).ToList();
        var progress = new ProofPoolProgressKiller(killAt: 3);

        var run = Run(items, degree: 2, progress: progress);

        Assert.Multiple(() =>
        {
            Assert.That(progress.Killed, Is.EqualTo(1), "one process was ended while it held an item");
            Assert.That(run.Rows.Select(row => row.Index), Is.EqualTo(Enumerable.Range(0, 8)), "every item has one row");
            Assert.That(progress.Finished.OrderBy(index => index), Is.EqualTo(Enumerable.Range(0, 8)), "and was done once");
            Assert.That(run.Rows.Count(row => row.Path == ProofPoolPath.Fresh), Is.EqualTo(1));
            Assert.That(run.Rows.Single(row => row.Path == ProofPoolPath.Fresh).Ending, Is.EqualTo(ProofPoolEnding.Exited));
            Assert.That(run.Rows.Select(row => row.Result.Verdict), Is.All.EqualTo(ProofCheckVerdict.Accepted));
        });
    }

    [Test]
    public void AFailedImportSendsTheItemsToTheFreshPathTest()
    {
        var items = Enumerable.Range(0, 4).Select(index => ProofPoolFake.Item($"wit_fault_import_{index}", "", m_folder, ["FakeFails"])).ToList();

        var run = Run(items);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows.Select(row => row.Ending), Is.All.EqualTo(ProofPoolEnding.NotImported));
            Assert.That(run.Rows.Select(row => row.Path), Is.All.EqualTo(ProofPoolPath.Fresh));
            Assert.That(run.Stats.ImportsFailed, Is.EqualTo(ProofPoolOptions.DEFAULT_IMPORT_ATTEMPTS), "a place stops trying after the attempts the options allow");
            Assert.That(m_fresh, Has.Count.EqualTo(4));
        });
    }

    [Test]
    public void AProcessThatDidNotImportAndDoesNotSayItJudgesNoItemTest()
    {
        var items = new[]
        {
            ProofPoolFake.Item("wit_fault_empty_right", "", m_folder, ["FakeEmpty"]),
            ProofPoolFake.Item("wit_fault_empty_wrong", "reject", m_folder, ["FakeEmpty"]),
            ProofPoolFake.Item("wit_fault_empty_last", "", m_folder, ["FakeEmpty"])
        };

        // The fresh path is the stand-in of lean's here, so that the items have verdicts of their own.
        var run = Run(items, real: true);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows.Select(row => row.Result.Verdict), Is.EqualTo(new[] { ProofCheckVerdict.Accepted, ProofCheckVerdict.Rejected, ProofCheckVerdict.Accepted }),
                "no challenge of them is said not to elaborate");
            Assert.That(run.Rows.Select(row => (row.Path, row.Ending)), Is.All.EqualTo((ProofPoolPath.Fresh, ProofPoolEnding.NotImported)));
            Assert.That(run.Stats.ImportsFailed, Is.EqualTo(ProofPoolOptions.DEFAULT_IMPORT_ATTEMPTS));
            Assert.That(run.Stats.Describe(), Does.Contain("(2 could not import)").And.Contain("did not show the profile: expected token"), "the log says what it answered");
        });
    }

    [Test]
    public void AProcessThatImportsAfterOneThatDidNotServesThePlaceTest()
    {
        var items = Enumerable.Range(0, 4).Select(index => ProofPoolFake.Item($"wit_fault_once_{index}", "", m_folder, ["FakeEmptyOnce"])).ToList();

        var run = Run(items);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows.Select(row => row.Path), Is.EqualTo(new[] { ProofPoolPath.Fresh, ProofPoolPath.Pool, ProofPoolPath.Pool, ProofPoolPath.Pool }));
            Assert.That(run.Rows.Select(row => row.Result.Verdict), Is.All.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(run.Stats.ImportsFailed, Is.EqualTo(1));
            Assert.That(run.Stats.Processes, Is.EqualTo(2));
            Assert.That(run.Stats.ImportSeconds, Has.Count.EqualTo(1), "an import that failed is none of those that succeeded");
        });
    }

    [Test]
    public void AFreshRunOfThePoolTheMachineEndedIsRunOnceMoreTest()
    {
        var item = ProofPoolFake.Item("wit_fault_again", "broken", m_folder, ["FakeEmpty"]);

        var run = Run([item], real: true);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows[0].Result.Cause, Is.EqualTo(ProofCheckCause.ProfileNotLoaded));
            Assert.That(File.ReadAllText(Path.Combine(item.Folder, "fake_item_runs.txt")), Is.EqualTo("2"));
        });
    }

    [Test]
    public void ACancelEndsEveryProcessAndLeavesNoItemWithoutARowTest()
    {
        var items = Enumerable.Range(0, 5).Select(index => ProofPoolFake.Item($"wit_fault_cancel_{index}", "hang", m_folder)).ToList();
        var progress = new ProofPoolProgressKiller(killAt: 0);
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        var watch = Stopwatch.StartNew();

        var run = Run(items, degree: 2, progress: progress, token: cancel.Token);

        Assert.Multiple(() =>
        {
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(40)));
            Assert.That(run.Rows, Has.Count.EqualTo(5));
            Assert.That(run.Rows.Select(row => row.Ending), Is.All.EqualTo(ProofPoolEnding.Cancelled));
            Assert.That(run.Rows.Select(row => row.Result.Execution), Is.All.EqualTo(ProofCheckExecution.Cancelled));
            Assert.That(progress.Processes, Is.Not.Empty);
            Assert.That(progress.Processes.Select(Ended), Is.All.True, "no pooled process runs on");
            Assert.That(m_fresh, Is.Empty);
        });
    }

    #endregion

    #region Tools

    private ProofPoolRun Run(IReadOnlyList<ProofLeanItem> items, int degree = 1, long memoryCap = 0, IProofPoolProgress? progress = null, bool real = false, CancellationToken token = default)
    {
        var run = ProofPool.Run(m_setup, items, new ProofPoolOptions
        {
            Degree = degree,
            Folder = Path.Combine(m_folder, "pool"),
            MemoryCap = memoryCap,
            Fresh = real ? null : ProofPoolFake.Fresh(m_fresh),
            Progress = progress,
            Admission = ProofDegreeFake.Roomy()
        }, token);
        TestContext.Out.WriteLine(run.Stats.Describe());
        return run;
    }

    private static bool Ended(int process)
    {
        try
        {
            using var found = Process.GetProcessById(process);
            return found.HasExited;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    #endregion
}
