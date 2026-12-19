using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Diagnostics;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Diagnostics;

/// <summary>
/// The pool in totals: the machines that confirm, those among the checking ones that measured themselves on
/// the profile, and no classes of free memory; and a host that cannot say, which is null and never a nought.
/// </summary>
[TestFixture]
public sealed class ProofPoolTests
{
    #region Pool Tests

    [Test]
    public async Task TheMachinesAreCountedByWhatTheyTakeTest()
    {
        var pool = new ProofPoolNodesFake()
            .With<WitActivityProofConfirmBatch>(5)
            .With<WitActivityProofCheckBatch>(Measured(), Measured(), ProofBenchmark.Unmeasured("too full"), WitBenchmarkResult.Default);

        var totals = await ProofPool.SummarizeAsync(Services(pool), NullLogger.Instance);

        Assert.Multiple(() =>
        {
            Assert.That(totals!.Nodes, Is.EqualTo(5), "whatever checks can confirm too");
            Assert.That(totals.WithProfile.Select(count => (count.Name, count.Count)), Is.EqualTo(new[] { (ProofProfilePins.ID, 2) }));
            Assert.That(totals.WithCapFree, Is.Null, "a host does not know how much of a machine is free");
        });
    }

    [TestCase(0, 1.5, ProofBenchmark.UNIT, 0)]
    [TestCase(3, 0.0, ProofBenchmark.UNIT, 0)]
    [TestCase(3, 1.5, "proof-bench@v0", 0)]
    [TestCase(3, 1.5, ProofBenchmark.UNIT, 1)]
    public async Task AMachineHoldsTheProfileWhenItWasMeasuredOnItTest(int iterations, double rate, string unit, int counted)
    {
        var pool = new ProofPoolNodesFake().With<WitActivityProofCheckBatch>(new WitBenchmarkResult { Iterations = iterations, Rate = rate, Unit = unit });

        var totals = await ProofPool.SummarizeAsync(Services(pool), NullLogger.Instance);

        Assert.That(totals!.WithProfile.Single().Count, Is.EqualTo(counted));
    }

    [Test]
    public async Task AnEmptyPoolIsANoughtTest()
    {
        var totals = await ProofPool.SummarizeAsync(Services(new ProofPoolNodesFake()), NullLogger.Instance);

        Assert.That((totals!.Nodes, totals.WithProfile.Single().Count), Is.EqualTo((0, 0)));
    }

    #endregion

    #region Preparation Tests

    [Test]
    public async Task TheMachinesOfAPreparationAreThoseThatTakeItTest()
    {
        var pool = new ProofPoolNodesFake().With<WitActivityProofConfirmBatch>(5).With<WitActivityProofPrepareProfile>(3);

        Assert.That(await ProofPool.PreparationsAsync(Services(pool), NullLogger.Instance), Is.EqualTo(3));
        Assert.That(await ProofPool.PreparationsAsync(Services(new ProofPoolNodesFake()), NullLogger.Instance), Is.Zero);
    }

    #endregion

    #region Host Tests

    [Test]
    public async Task AHostWithoutANodesManagerCannotSayTest()
    {
        foreach (var services in new IServiceProvider?[] { null, new ProofTestServices() })
        {
            Assert.That(await ProofPool.SummarizeAsync(services, NullLogger.Instance), Is.Null);
            Assert.That(await ProofPool.PreparationsAsync(services, NullLogger.Instance), Is.Null);
        }
    }

    [Test]
    public async Task AHostThatCouldNotAnswerCannotSayTest()
    {
        var log = new ProofTestLogger();
        var pool = Services(new ProofPoolNodesFake { Failure = new TimeoutException("no answer") });

        Assert.That(await ProofPool.SummarizeAsync(pool, log), Is.Null);
        Assert.That(await ProofPool.PreparationsAsync(pool, log), Is.Null);
        Assert.That(log.Text, Does.Contain(nameof(WitActivityProofConfirmBatch)).And.Contain(nameof(WitActivityProofPrepareProfile)));
    }

    [Test]
    public void ACancelIsNotAHostThatCannotSayTest()
    {
        var pool = Services(new ProofPoolNodesFake { Failure = new OperationCanceledException() });

        Assert.That(() => ProofPool.SummarizeAsync(pool, NullLogger.Instance), Throws.InstanceOf<OperationCanceledException>());
    }

    #endregion

    #region Tools

    private static WitBenchmarkResult Measured()
    {
        return ProofBenchmark.Rate(answered: 8, entries: 8, elapsed: TimeSpan.FromSeconds(2), degree: 4);
    }

    private static ProofTestServices Services(IWitNodesManager pool)
    {
        return new ProofTestServices((typeof(IWitNodesManager), pool));
    }

    #endregion
}
