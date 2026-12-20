using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Tests.Processes;

/// <summary>
/// The commit a verification leaves to the machine's other programs (Windows), by figures the test sets: what a page file
/// grew by is in the limit and no longer in what it may still grow by, so it is counted once.
/// </summary>
[TestFixture]
public sealed class ProofProcessMeterCommitTests
{
    #region Constants

    private const long GIB = 1L << 30;

    #endregion

    #region Tests

    // The commit's limit, what is charged of it, what the page files may still grow by, all in GiB: whether the floor of 8 acts.
    [TestCase(40, 10, 20, false)]
    [TestCase(40, 39, 8, false)]
    [TestCase(40, 39, 6, true)]
    [TestCase(60, 51, 0, false, TestName = "{m}(a page file that has grown to its end)")]
    [TestCase(60, 53, 0, true)]
    public void TheFloorIsHeldByWhatCanStillBeChargedTest(long limit, long charge, long growth, bool acts)
    {
        var meter = new ProofProcessMeterCommit(8 * GIB, () => growth * GIB, () => (limit * GIB, charge * GIB));

        Assert.That(meter.Free(), Is.EqualTo((limit - charge + growth) * GIB));
        Assert.That(Acts(meter), Is.EqualTo(acts));
    }

    [Test]
    public void WhatAPageFileGrewByIsCountedOnceTest()
    {
        // A limit of 40 GiB that may grow by 20: the verification is charged until the page file has grown by all of it.
        var (limit, charge, growth, reads) = (40 * GIB, 10 * GIB, 20 * GIB, 0);
        var meter = new ProofProcessMeterCommit(8 * GIB, () => { reads++; return growth; }, () => (limit, charge));
        var before = meter.Free();
        meter.Free();
        Assert.That(reads, Is.EqualTo(1), "the page files are read when the limit changed, not at every look");

        (limit, charge, growth) = (60 * GIB, 53 * GIB, 0);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(50 * GIB));
            Assert.That(meter.Free(), Is.EqualTo(7 * GIB), "and not 27, with the growth of before");
            Assert.That(Acts(meter), Is.True);
        });
    }

    [Test]
    public void FiguresThatCannotBeReadEndNothingTest()
    {
        var meter = new ProofProcessMeterCommit(8 * GIB, () => 0, () => null);

        Assert.That(meter.Free(), Is.EqualTo(-1));
        Assert.That(Acts(meter), Is.False);
    }

    #endregion

    #region Tools

    private static bool Acts(ProofProcessMeterCommit meter)
    {
        using var tree = ProofProcessTree.Start(Mock.ProofProcessPrograms.Shell("exit 0", "exit 0", TimeSpan.FromSeconds(30)));
        meter.Sample(tree);
        return meter.CapActed;
    }

    #endregion
}
