using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Run;

/// <summary>
/// Answers the host refuses before it compares anything, each once, from a node that is honest afterwards: the rows of
/// another chunk under its own chunk's name (<c>content</c>), an answer that names another chunk than the one its task
/// was for (<c>other_package</c>, caught by the platform's binding), and an archive broken in one of the ways the
/// checker reads (<c>content</c>). Every chunk is rendered twice, so the chunk left with one answer goes out once more,
/// to two machines, and the run completes with the honest frames.
/// </summary>
[TestFixture]
public sealed class VisionRunRefusalTests : VisionRunTestBase
{
    #region Tests

    [Test]
    public async Task AnAnswerWithAnotherChunksRowsIsRefusedTest()
    {
        var run = await RunOnceAsync(VisionRigBehaviours.FOREIGN_ROWS);

        Assert.Multiple(() =>
        {
            Assert.That(run.Summary("rejected", VisionRunWords.CONTENT), Is.EqualTo(1));
            Assert.That(run.Summary("rejected_results"), Is.EqualTo(1));
            AssertRepairedOnce(run);
        });
    }

    [Test]
    public async Task AnAnswerNamingAnotherChunkIsCaughtByItsBindingTest()
    {
        var run = await RunOnceAsync(VisionRigBehaviours.FOREIGN_NAME);

        Assert.Multiple(() =>
        {
            Assert.That(run.Summary("rejected", VisionRunWords.OTHER_PACKAGE), Is.EqualTo(1), "returned for one chunk's task, naming another");
            Assert.That(run.Summary("rejected_results"), Is.EqualTo(1));
            AssertRepairedOnce(run);
        });
    }

    [Test]
    public async Task ABrokenArchiveIsRefusedTest()
    {
        var run = await RunOnceAsync(VisionRigBehaviours.BROKEN_ARCHIVE);

        Assert.Multiple(() =>
        {
            Assert.That(run.Summary("rejected", VisionRunWords.CONTENT), Is.EqualTo(1), "an entry with an extra field");
            Assert.That(run.Summary("rejected_results"), Is.EqualTo(1));
            AssertRepairedOnce(run);
        });
    }

    #endregion

    #region Tools

    private Task<VisionRigRun> RunOnceAsync(string behaviour)
    {
        var scenario = new VisionRigScenario
        {
            Nodes = [new VisionRigNodeSpec { Platform = 0, Behaviour = behaviour, Times = 1 }, VisionRigNodeSpec.Honest(), VisionRigNodeSpec.Honest()]
        };

        return RunAsync(Script("VisionDataset"), scenario, Options(1, 128, rate: 1));
    }

    private static void AssertRepairedOnce(VisionRigRun run)
    {
        Assert.That(run.Summary("repairs"), Is.EqualTo(1), "the chunk left with one answer");
        Assert.That(run.Summary("repairs_by_reason", VisionRunWords.COPIES_SHORT), Is.EqualTo(1));
        Assert.That(run.FanOut(VisionRunWords.REPAIR), Is.EqualTo((1L, 2L, 1L, 1L, 0L)), "once more, to two machines");
        Assert.That(run.Summary("lies"), Is.Zero, "a refused answer is no answer, never a lie");
        Assert.That(run.Summary("disputes"), Is.Zero);
        Assert.That(run.Ledger.Chunks.Single(chunk => chunk.RepairReason.Length > 0).Assurance, Is.EqualTo(VisionRunWords.AGREED));
        Assert.That(run.SampleLines().ToDictionary(line => line.GetProperty("frame").GetInt32(), line => line.GetProperty("label_digest").GetString()),
            Is.EqualTo(HonestDigests(1, 128)));
    }

    #endregion
}
