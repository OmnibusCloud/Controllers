using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Run;

/// <summary>
/// A liar: a node that moves an object one pixel on every fourth frame, its rows recomputed so that they hold. Every
/// chunk is rendered twice, so each of its answers meets an honest one: the copies disagree, three more machines settle
/// it, and every answer of the liar is counted as a lie. The dataset is the honest frames.
/// </summary>
[TestFixture]
public sealed class VisionRunLiarTests : VisionRunTestBase
{
    #region Tests

    [Test]
    public async Task ALiarThatShiftsBoxesIsCaughtAndTheDisputesResolvedTest()
    {
        var scenario = new VisionRigScenario
        {
            Nodes = [new VisionRigNodeSpec { Platform = 0, Behaviour = VisionRigBehaviours.SHIFTED }, VisionRigNodeSpec.Honest(), VisionRigNodeSpec.Honest()]
        };
        var run = await RunAsync(Script("VisionDataset"), scenario, Options(1, 128, rate: 1));
        var liar = scenario.Answers.Where(answer => answer.Behaviour == VisionRigBehaviours.SHIFTED).ToList();
        var lied = liar.Select(answer => answer.FirstFrame).Distinct().Count();
        using var integrity = JsonDocument.Parse(run.Integrity);
        var disputes = integrity.RootElement.GetProperty("disputes").EnumerateArray().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(lied, Is.GreaterThan(0), "the liar answered a chunk");
            Assert.That(run.Summary("disagreements"), Is.EqualTo(lied), "every chunk it answered first");
            Assert.That(run.Summary("disputes"), Is.EqualTo(lied));
            Assert.That(run.Summary("dispute_outcomes", VisionRunWords.RESOLVED), Is.EqualTo(lied));
            Assert.That(run.Summary("lies"), Is.EqualTo(liar.Count), "every answer of the liar, in the main fan-out and in the dispute round");
            Assert.That(run.Summary("chunks_with_lies"), Is.EqualTo(lied));
            Assert.That(disputes.Select(dispute => dispute.GetProperty("agreeing").GetInt32()), Is.All.EqualTo(2), "two honest machines of three");
            Assert.That(disputes.SelectMany(dispute => dispute.GetProperty("frames_that_differ").EnumerateArray().Select(frame => frame.GetInt32())),
                Is.All.Matches<int>(frame => frame % 4 == 1), "the frames the liar moved");
            Assert.That(run.SampleLines().ToDictionary(line => line.GetProperty("frame").GetInt32(), line => line.GetProperty("label_digest").GetString()),
                Is.EqualTo(HonestDigests(1, 128)), "the dataset takes the honest labels");
            Assert.That(run.Alarms(), Does.Contain(VisionRunWords.ALARM_LIES));
            Assert.That(run.Alarms(), Does.Not.Contain(VisionRunWords.ALARM_DISPUTED));
        });
    }

    #endregion
}
