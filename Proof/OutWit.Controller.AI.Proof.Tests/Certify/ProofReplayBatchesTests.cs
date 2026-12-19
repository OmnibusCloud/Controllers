using OutWit.Controller.AI.Proof.Certify;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// The fast stage's batches: one a machine the host's planner counts, runs of the manifest's modules in its order, every
/// module exactly once, the sizes within one of each other; 64 modules a batch when the host cannot count; never more
/// batches than modules nor than 1,024.
/// </summary>
[TestFixture]
public sealed class ProofReplayBatchesTests
{
    #region Batch Tests

    [TestCase(794, 10, 10, 80, 79)]
    [TestCase(794, 1, 1, 794, 794)]
    [TestCase(10, 4, 4, 3, 2)]
    [TestCase(6, 3, 3, 2, 2)]
    [TestCase(3, 8, 3, 1, 1)]
    [TestCase(794, null, 13, 62, 61)]
    [TestCase(64, null, 1, 64, 64)]
    [TestCase(65, null, 2, 33, 32)]
    [TestCase(5_000, 2_000, 1_024, 5, 4)]
    [TestCase(7, 0, 1, 7, 7)]
    public void TheBatchesAreOneAMachineWithinOneOfEachOtherTest(int modules, int? machines, int count, int largest, int smallest)
    {
        var batches = ProofReplayBatches.Of(modules, machines);

        Assert.Multiple(() =>
        {
            Assert.That(batches, Has.Count.EqualTo(count));
            Assert.That(batches.Max(batch => batch.Count), Is.EqualTo(largest));
            Assert.That(batches.Min(batch => batch.Count), Is.EqualTo(smallest));
        });
    }

    [TestCase(794, 10)]
    [TestCase(1, null)]
    [TestCase(1_000, 7)]
    [TestCase(5_000, null)]
    public void EveryModuleIsInOneBatchInTheManifestsOrderTest(int modules, int? machines)
    {
        var batches = ProofReplayBatches.Of(modules, machines);

        Assert.Multiple(() =>
        {
            Assert.That(batches.SelectMany(batch => batch), Is.EqualTo(Enumerable.Range(0, modules)), "each once, in order");
            Assert.That(batches.All(batch => batch.Count > 0 && batch[^1] - batch[0] == batch.Count - 1), Is.True, "each a run of the list");
        });
    }

    [Test]
    public void NoModuleIsNoBatchTest()
    {
        Assert.That(() => ProofReplayBatches.Of(0, 3), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    #endregion
}
