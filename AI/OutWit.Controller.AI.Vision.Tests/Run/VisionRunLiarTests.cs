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
            Assert.That(disputes.Select(dispute => dispute.GetProperty("frames_beyond_tolerance").GetRawText()),
                Is.EqualTo(disputes.Select(dispute => dispute.GetProperty("frames_that_differ").GetRawText())), "every frame it moved, it moved beyond the tolerance");
            Assert.That(run.FanOut(VisionRunWords.RECHECK).Chunks, Is.Zero, "every chunk was rendered twice: none rests on one answer");
            Assert.That(run.SampleLines().ToDictionary(line => line.GetProperty("frame").GetInt32(), line => line.GetProperty("label_digest").GetString()),
                Is.EqualTo(HonestDigests(1, 128)), "the dataset takes the honest labels");
            Assert.That(run.Alarms(), Does.Contain(VisionRunWords.ALARM_LIES));
            Assert.That(run.Alarms(), Does.Not.Contain(VisionRunWords.ALARM_DISPUTED));
        });
    }

    /// <summary>
    /// The test fleet's empty-labels drill: one machine of three returns rows without an object for every chunk it is
    /// given, and a quarter of the chunks is sampled. A frame without objects is legitimate, so only the copies see the
    /// lie. Once they have, no chunk the dataset takes rests on one machine's answer: every frame is <c>agreed</c> or
    /// <c>resolved</c>, or excluded with its word, and no frame of the liar is in the dataset.
    /// </summary>
    [Test]
    public async Task ACaughtLiarLeavesNoUncheckedChunkTest()
    {
        const int frames = 1024;
        var scenario = new VisionRigScenario
        {
            Nodes = [new VisionRigNodeSpec { Platform = 0, Behaviour = VisionRigBehaviours.EMPTY }, VisionRigNodeSpec.Honest(), VisionRigNodeSpec.Honest()]
        };
        var run = await RunAsync(Script("VisionDataset"), scenario, Options(1, frames, rate: 0.25));
        var honest = HonestDigests(1, frames);
        var lines = run.SampleLines();
        var taken = lines.Where(line => line.GetProperty("status").GetString() == VisionRunWords.OK).ToList();
        var liars = taken.Where(line => line.GetProperty("label_digest").GetString() != honest[line.GetProperty("frame").GetInt32()])
            .Select(line => line.GetProperty("frame").GetInt32()).ToList();
        using var integrity = JsonDocument.Parse(run.Integrity);
        var rounds = integrity.RootElement.GetProperty("fan_outs").EnumerateArray().ToDictionary(item => item.GetProperty("round").GetString()!, item => item.Clone());
        var answered = scenario.Answers.Count(answer => answer.Behaviour == VisionRigBehaviours.EMPTY);
        TestContext.Out.WriteLine($"the liar answered {answered} time(s); the dataset holds {liars.Count} frame(s) of it");

        Assert.Multiple(() =>
        {
            Assert.That(run.Summary("lies"), Is.GreaterThan(0), "the copies of the sampled share caught the liar");
            Assert.That(liars, Is.Empty, "no frame of the liar is in the dataset");
            Assert.That(taken.Select(line => line.GetProperty("assurance").GetString()), Is.All.AnyOf(VisionRunWords.AGREED, VisionRunWords.RESOLVED),
                "every frame the dataset takes rests on two machines or on a dispute's majority");
            Assert.That(lines.Where(line => line.GetProperty("status").GetString() != VisionRunWords.OK).Select(line => line.GetProperty("status").GetString()),
                Is.All.AnyOf(VisionRunWords.STRUCTURAL, VisionRunWords.DISPUTED, VisionRunWords.NO_RESULT), "every other frame is excluded with its word");
            Assert.That(run.Summary("one_copy"), Is.Zero, "no chunk rests on one copy");
            Assert.That(rounds.Keys, Is.EqualTo(VisionRunWords.ROUNDS), "the integrity document counts the round, in the order the rounds ran");
            if (rounds.TryGetValue(VisionRunWords.RECHECK, out var recheck))
            {
                Assert.That(recheck.GetProperty("chunks").GetInt32(), Is.EqualTo(32 - run.FanOut(VisionRunWords.MAIN).Selected),
                    "every chunk the render did not sample went once more to two machines");
                Assert.That(recheck.GetProperty("copies").GetInt32(), Is.EqualTo(2));
                Assert.That(recheck.GetProperty("reason").GetString(), Is.EqualTo(VisionRunWords.DIGESTS_DIFFER), "why it ran: copies disagreed");
            }
        });
    }

    #endregion
}
