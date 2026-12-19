using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Tests.Mock;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Tests.Run;

/// <summary>
/// A node's fault and a lost answer, in a preview, which asks for no copies: each leaves its chunk without an answer,
/// and each such chunk goes out once more, to two machines, whose answers settle it as two machines' (<c>agreed</c>).
/// </summary>
[TestFixture]
public sealed class VisionRunRepairTests : VisionRunTestBase
{
    #region Tests

    [Test]
    public async Task AFaultAndALostAnswerAreRepairedOnceOnTwoMachinesTest()
    {
        var scenario = new VisionRigScenario
        {
            Nodes =
            [
                new VisionRigNodeSpec { Platform = 0, Behaviour = VisionRigBehaviours.FAULT, Times = 1 },
                new VisionRigNodeSpec { Platform = 0, Behaviour = VisionRigBehaviours.LOST, Times = 1 },
                VisionRigNodeSpec.Honest()
            ]
        };
        var run = await RunAsync(Script("VisionPreview"), scenario, Options(1, 32));
        var repaired = run.Ledger.Chunks.Where(chunk => chunk.RepairReason.Length > 0).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(scenario.Answers.Count(answer => answer.Behaviour == VisionRigBehaviours.FAULT), Is.EqualTo(1), "a node said it could not render a chunk");
            Assert.That(scenario.Answers.Count(answer => answer.Behaviour == VisionRigBehaviours.LOST), Is.EqualTo(1), "a node's answer was lost");
            Assert.That(run.Summary("node_faults_by_code", RenderAnnotatedFault.BLENDER_FAILED), Is.EqualTo(1));
            Assert.That(run.Summary("repairs"), Is.EqualTo(2));
            Assert.That(run.Summary("repairs_by_reason", VisionRunWords.NODE_FAULT), Is.EqualTo(1));
            Assert.That(run.Summary("repairs_by_reason", VisionRunWords.NO_ANSWER), Is.EqualTo(1));
            Assert.That(run.FanOut(VisionRunWords.MAIN), Is.EqualTo((4L, 2L, 0L, 0L, 2L)), "two of four chunks came back without an answer");
            Assert.That(run.FanOut(VisionRunWords.REPAIR), Is.EqualTo((2L, 2L, 2L, 2L, 0L)), "once more, to two machines each");
            Assert.That(run.Summary("no_result"), Is.Zero);
            Assert.That(repaired.Select(chunk => chunk.Assurance), Is.All.EqualTo(VisionRunWords.AGREED), "two answers bound within one fan-out");
            Assert.That(repaired.Select(chunk => chunk.Answers.Count(answer => answer.Round == VisionRunWords.REPAIR && answer.Taken)), Is.All.EqualTo(2));
            Assert.That(run.SampleLines().Select(line => line.GetProperty("status").GetString()), Is.All.EqualTo(VisionRunWords.OK));
        });
    }

    #endregion
}
