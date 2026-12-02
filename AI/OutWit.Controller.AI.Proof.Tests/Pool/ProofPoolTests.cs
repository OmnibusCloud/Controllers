using System.Collections.Concurrent;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Pool;

/// <summary>
/// The pool on its honest path, without Lean (the stand-in of <see cref="ProofPoolFake"/>): every
/// item answered by a pooled process that imported the header once, read by the fresh path's
/// reader and classifier, in the items' order, one row each; the command is the text after the
/// import lines, run in the import's environment (the stand-in refuses anything else); each item
/// has a nonce of its own, so a report that repeats another item's is no report; a pooled process
/// is recycled after its items, when it grows, and for another header.
/// </summary>
[TestFixture]
public sealed class ProofPoolTests
{
    #region Fields

    private string m_folder = null!;
    private ProofLeanSetup m_setup = null!;
    private ConcurrentDictionary<string, long> m_fresh = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = Path.Combine(Path.GetTempPath(), "proof-pool-" + Guid.NewGuid().ToString("N"));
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

    #region Answer Tests

    [Test]
    public void EveryItemIsAnsweredByThePoolInItsOrderTest()
    {
        var items = Enumerable.Range(0, 6).Select(index => ProofPoolFake.Item($"wit_pool_honest_{index}", "", m_folder)).ToList();

        var run = Run(items, degree: 2);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows.Select(row => row.Index), Is.EqualTo(Enumerable.Range(0, 6)));
            Assert.That(run.Rows.Select(row => row.Path), Is.All.EqualTo(ProofPoolPath.Pool));
            Assert.That(run.Rows.Select(row => row.Ending), Is.All.EqualTo(ProofPoolEnding.Answered));
            Assert.That(run.Rows.Select(row => row.Result.Verdict), Is.All.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(run.Rows.Select(row => row.Result.Lean), Is.All.EqualTo("fake"));
            Assert.That(run.Stats.Processes, Is.EqualTo(2), "one import a place");
            Assert.That(run.Stats.Pooled, Is.EqualTo(6));
            Assert.That(m_fresh, Is.Empty);
        });
    }

    [Test]
    public void AnAnswerThatRejectsIsTheItemsResultTest()
    {
        var run = Run([ProofPoolFake.Item("wit_pool_reject", "reject", m_folder)]);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows[0].Path, Is.EqualTo(ProofPoolPath.Pool));
            Assert.That(run.Rows[0].Result.Verdict, Is.EqualTo(ProofCheckVerdict.Rejected));
            Assert.That(run.Rows[0].Result.FirstError, Is.EqualTo("unsolved goals"));
            Assert.That(m_fresh, Is.Empty);
        });
    }

    [Test]
    public void AReportWithAnotherItemsNonceIsNoReportTest()
    {
        // The second item's report repeats the nonce the first item was given.
        var run = Run([ProofPoolFake.Item("wit_pool_first", "", m_folder), ProofPoolFake.Item("wit_pool_stale", "stale", m_folder)]);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows[0].Path, Is.EqualTo(ProofPoolPath.Pool));
            Assert.That(run.Rows[1].Ending, Is.EqualTo(ProofPoolEnding.Undetermined));
            Assert.That(run.Rows[1].Path, Is.EqualTo(ProofPoolPath.Fresh));
            Assert.That(m_fresh.Keys, Is.EquivalentTo(new[] { "wit_pool_stale" }));
        });
    }

    #endregion

    #region Recycle Tests

    [Test]
    public void AProcessIsRecycledAfterItsItemsTest()
    {
        var items = Enumerable.Range(0, 5).Select(index => ProofPoolFake.Item($"wit_pool_count_{index}", "", m_folder)).ToList();

        var run = Run(items, recycleItems: 2);

        Assert.Multiple(() =>
        {
            Assert.That(run.Stats.Recycles(ProofPoolRecycle.Items), Is.EqualTo(2));
            Assert.That(run.Stats.Processes, Is.EqualTo(3));
            Assert.That(run.Rows.Select(row => row.Path), Is.All.EqualTo(ProofPoolPath.Pool));
        });
    }

    [Test]
    public void AProcessThatGrowsIsRecycledTest()
    {
        var items = new[] { ProofPoolFake.Item("wit_pool_grow", "grow 200", m_folder), ProofPoolFake.Item("wit_pool_after", "", m_folder) };

        var run = Run(items, growth: 64L << 20);

        Assert.Multiple(() =>
        {
            Assert.That(run.Stats.Recycles(ProofPoolRecycle.Growth), Is.EqualTo(1));
            Assert.That(run.Stats.Processes, Is.EqualTo(2));
            Assert.That(run.Stats.PeakPrivate, Is.GreaterThan(150L << 20), "what the process held after the item is read");
            Assert.That(run.Rows.Select(row => row.Path), Is.All.EqualTo(ProofPoolPath.Pool));
        });
    }

    [Test]
    public void AProcessThatDoesNotGrowIsKeptTest()
    {
        var items = Enumerable.Range(0, 3).Select(index => ProofPoolFake.Item($"wit_pool_steady_{index}", "", m_folder)).ToList();

        var run = Run(items, growth: 64L << 20);

        Assert.Multiple(() =>
        {
            Assert.That(run.Stats.Recycles(ProofPoolRecycle.Growth), Is.Zero);
            Assert.That(run.Stats.Processes, Is.EqualTo(1));
        });
    }

    [Test]
    public void AnItemOfAnotherHeaderStartsAnotherProcessTest()
    {
        var items = new[]
        {
            ProofPoolFake.Item("wit_pool_header_a", "", m_folder),
            ProofPoolFake.Item("wit_pool_header_b", "", m_folder, ["Mathlib", "Mathlib.Tactic"]),
            ProofPoolFake.Item("wit_pool_header_c", "", m_folder, ["Mathlib", "Mathlib.Tactic"])
        };

        var run = Run(items);

        Assert.Multiple(() =>
        {
            Assert.That(run.Stats.Recycles(ProofPoolRecycle.Header), Is.EqualTo(1));
            Assert.That(run.Stats.Processes, Is.EqualTo(2));
            Assert.That(run.Rows.Select(row => row.Path), Is.All.EqualTo(ProofPoolPath.Pool));
        });
    }

    #endregion

    #region Refusal Tests

    [Test]
    public void APoolWithoutAProgramIsRefusedTest()
    {
        var setup = new ProofLeanSetup { Root = m_setup.Root };

        Assert.Throws<ArgumentException>(() => ProofPool.Run(setup, [], new ProofPoolOptions { Degree = 1, Folder = m_folder }));
    }

    [Test]
    public void ADegreeBelowOneIsRefusedTest()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ProofPool.Run(m_setup, [], new ProofPoolOptions { Degree = 0, Folder = m_folder }));
    }

    [Test]
    public void NoItemsMeanNoProcessTest()
    {
        var run = Run([]);

        Assert.Multiple(() =>
        {
            Assert.That(run.Rows, Is.Empty);
            Assert.That(run.Stats.Processes, Is.Zero);
        });
    }

    #endregion

    #region Tools

    private ProofPoolRun Run(IReadOnlyList<ProofLeanItem> items, int degree = 1, int recycleItems = 150, long growth = 0)
    {
        var run = ProofPool.Run(m_setup, items, new ProofPoolOptions
        {
            Degree = degree,
            Folder = Path.Combine(m_folder, "pool"),
            RecycleItems = recycleItems,
            RecycleGrowth = growth,
            Fresh = ProofPoolFake.Fresh(m_fresh),
            Admission = ProofDegreeFake.Roomy()
        });
        TestContext.Out.WriteLine(run.Stats.Describe());
        return run;
    }

    #endregion
}
