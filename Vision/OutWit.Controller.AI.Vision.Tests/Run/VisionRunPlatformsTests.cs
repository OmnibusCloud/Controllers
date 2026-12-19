using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Run;

/// <summary>
/// Honest copies across platforms: three nodes render as Linux, Windows and macOS, whose rows of the frame rendered on
/// three platforms differ within the tolerance (every second, third frame of a chunk has three label digests). Their
/// copies agree within the tolerance, and a dispute among them settles as <c>resolved</c>, not <c>no_majority</c>.
/// </summary>
[TestFixture]
public sealed class VisionRunPlatformsTests : VisionRunTestBase
{
    #region Tests

    [Test]
    public void TheThreePlatformsDifferWithinTheToleranceTest()
    {
        var frame = Enumerable.Range(1, 16).First(VisionRigFrames.IsPlatformFrame);
        var rows = Enumerable.Range(0, VisionRigFrames.PLATFORMS).Select(platform => VisionRigFrames.Rows([frame], platform)[0]).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(rows.Select(row => row.LabelDigest).Distinct().Count(), Is.EqualTo(3), "three digests");
            for (var a = 0; a < rows.Count; a++)
            {
                for (var b = a + 1; b < rows.Count; b++)
                    Assert.That(VisionRowComparison.Compare(rows[a], rows[b]).Agree, Is.EqualTo(VisionRowComparison.TOLERANCE), $"platforms {a} and {b}");
            }
        });
    }

    [Test]
    public async Task CopiesOfThreePlatformsAgreeWithinTheToleranceTest()
    {
        var run = await RunAsync(Script("VisionDataset"), VisionRigScenario.Honest(0, 1, 2), Options(1, 192, rate: 1));

        Assert.Multiple(() =>
        {
            Assert.That(run.Summary("chunks"), Is.EqualTo(6));
            Assert.That(run.Summary("compared"), Is.EqualTo(6), "every chunk on two machines, two platforms");
            Assert.That(run.Summary("agreements"), Is.EqualTo(6));
            Assert.That(run.Summary("agreements_within_tolerance"), Is.EqualTo(6), "the frames of three platforms differ by a pixel on a boundary");
            Assert.That(run.Summary("disagreements"), Is.Zero);
            Assert.That(run.Summary("disputes"), Is.Zero);
            Assert.That(run.Summary("lies"), Is.Zero, "an answer within the tolerance is never a lie");
            Assert.That(run.Ledger.Chunks.Select(chunk => (chunk.Assurance, chunk.Agreement)), Is.All.EqualTo((VisionRunWords.AGREED, VisionRowComparison.TOLERANCE)));
            Assert.That(run.SampleLines().Select(line => line.GetProperty("status").GetString()), Is.All.EqualTo(VisionRunWords.OK));
            Assert.That(run.Alarms(), Is.Empty);
        });
    }

    [Test]
    public async Task ADisputeAmongThreePlatformsIsResolvedTest()
    {
        // macOS lies the first time it answers a chunk; in the dispute round it answers it again, honestly, beside Linux
        // and Windows: three digests, every two within the tolerance.
        var scenario = new VisionRigScenario
        {
            Nodes = [VisionRigNodeSpec.Honest(0), VisionRigNodeSpec.Honest(1), new VisionRigNodeSpec { Platform = 2, Behaviour = VisionRigBehaviours.SHIFTED, FirstPerChunk = true }]
        };
        var run = await RunAsync(Script("VisionDataset"), scenario, Options(1, 192, rate: 1));
        var lies = scenario.Answers.Count(answer => answer.Behaviour == VisionRigBehaviours.SHIFTED);
        using var integrity = JsonDocument.Parse(run.Integrity);
        var disputes = integrity.RootElement.GetProperty("disputes").EnumerateArray().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(lies, Is.GreaterThan(0), "macOS answered a chunk of the main fan-out");
            Assert.That(run.Summary("disputes"), Is.EqualTo(lies), "every chunk it lied of");
            Assert.That(run.Summary("dispute_outcomes", VisionRunWords.RESOLVED), Is.EqualTo(lies));
            Assert.That(run.Summary("dispute_outcomes", VisionRunWords.NO_MAJORITY), Is.Zero, "three digests within the tolerance are a majority of three");
            Assert.That(run.Summary("lies"), Is.EqualTo(lies), "its first answers, and none of the honest ones");
            Assert.That(disputes.Select(dispute => dispute.GetProperty("agreeing").GetInt32()), Is.All.EqualTo(3));
            Assert.That(disputes.Select(dispute => dispute.GetProperty("copies").GetInt32()), Is.All.EqualTo(3));
            Assert.That(run.Ledger.Chunks.Where(chunk => chunk.DisputeCause.Length > 0).Select(chunk => (chunk.Assurance, chunk.Agreement)),
                Is.All.EqualTo((VisionRunWords.RESOLVED, VisionRowComparison.TOLERANCE)));
            Assert.That(run.Ledger.Chunks.SelectMany(chunk => chunk.Answers).Count(answer => answer.Lie), Is.EqualTo(lies));
            Assert.That(run.SampleLines().Select(line => line.GetProperty("status").GetString()), Is.All.EqualTo(VisionRunWords.OK));
            Assert.That(run.Alarms(), Does.Contain(VisionRunWords.ALARM_LIES));
        });
    }

    #endregion
}
