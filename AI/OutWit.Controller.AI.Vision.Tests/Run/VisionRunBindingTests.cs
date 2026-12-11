using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Run;

/// <summary>
/// The platform's binding of answers to chunks, through Vision's own return collection, and a platform that tells Vision
/// nothing: the same script with Render's return collection in its place, which is what Vision sees on a Grid older
/// than 1.4.0. Without the binding no two answers count as two machines, the documents say <c>unbound</c> and the run is
/// alarming; and a node that answers one chunk twice, which the binding would catch, gives that chunk a surplus that
/// goes to three more machines.
/// </summary>
[TestFixture]
public sealed class VisionRunBindingTests : VisionRunTestBase
{
    #region Tests

    [Test]
    public async Task VisionsOwnCollectionBindsEveryAnswerTest()
    {
        var run = await RunAsync(Script("VisionDataset"), VisionRigScenario.Honest(0, 0, 0), Options(1, 128, rate: 1));

        Assert.Multiple(() =>
        {
            Assert.That(run.SummaryText("binding"), Is.EqualTo(VisionRunWords.BOUND));
            Assert.That(run.Summary("results_bound"), Is.EqualTo(8), "four chunks, two copies each, every answer told");
            Assert.That(run.Summary("results_unbound"), Is.Zero);
            Assert.That(run.Ledger.Chunks.SelectMany(chunk => chunk.Answers).Select(answer => answer.Bound), Is.All.True);
            Assert.That(run.Ledger.Chunks.Select(chunk => chunk.Assurance), Is.All.EqualTo(VisionRunWords.AGREED), "two bound answers in one fan-out are two machines");
        });
    }

    [Test]
    public async Task AGridThatTellsNothingLeavesEveryAnswerUnboundTest()
    {
        var run = await RunAsync(Unbound("VisionDataset"), VisionRigScenario.Honest(0, 0, 0), Options(1, 64));
        using var dataset = JsonDocument.Parse(run.Dataset);

        Assert.Multiple(() =>
        {
            Assert.That(run.SummaryText("binding"), Is.EqualTo(VisionRunWords.UNBOUND));
            Assert.That(run.Summary("results_bound"), Is.Zero);
            Assert.That(run.Summary("results_unbound"), Is.EqualTo(3));
            Assert.That(run.Summary("compared"), Is.EqualTo(1), "copies are still compared");
            Assert.That(run.Ledger.Chunks.Select(chunk => chunk.Assurance).Order(), Is.EqualTo(new[] { VisionRunWords.ONE_COPY, VisionRunWords.UNBOUND }),
                "never counted as two machines");
            Assert.That(dataset.RootElement.GetProperty("assurance").GetProperty(VisionRunWords.UNBOUND).GetInt32(), Is.EqualTo(32));
            Assert.That(dataset.RootElement.GetProperty("assurance").GetProperty(VisionRunWords.AGREED).GetInt32(), Is.Zero);
            Assert.That(run.Alarms(), Does.Contain(VisionRunWords.ALARM_NOT_BOUND));
        });
    }

    [Test]
    public async Task ASecondAnswerOfAChunkIsASurplusSettledByThreeMoreMachinesTest()
    {
        // Unbound, a node that holds two chunks answers the second one's task with a second answer of the first: the first
        // chunk comes back with three answers of the two asked for, the second with one.
        var scenario = new VisionRigScenario
        {
            Nodes = [new VisionRigNodeSpec { Platform = 0, Behaviour = VisionRigBehaviours.TWICE, Times = 1 }, VisionRigNodeSpec.Honest(), VisionRigNodeSpec.Honest()]
        };
        var run = await RunAsync(Unbound("VisionDataset"), scenario, Options(1, 192, rate: 1));
        var twice = scenario.Answers.Count(answer => answer.Behaviour == VisionRigBehaviours.TWICE);

        Assert.Multiple(() =>
        {
            Assert.That(twice, Is.EqualTo(1), "the node held two chunks");
            Assert.That(run.Summary("dispute_causes", VisionRunWords.SURPLUS), Is.EqualTo(1));
            Assert.That(run.Summary("dispute_causes", VisionRunWords.DIGESTS_DIFFER), Is.Zero);
            Assert.That(run.Summary("dispute_outcomes", VisionRunWords.RESOLVED), Is.EqualTo(1), "three more machines settle it");
            Assert.That(run.Summary("repairs_by_reason", VisionRunWords.COPIES_SHORT), Is.EqualTo(1), "the chunk it left with one answer");
            Assert.That(run.Summary("lies"), Is.Zero, "its second answer is the first one's labels: no lie, a surplus");
            Assert.That(run.SummaryText("binding"), Is.EqualTo(VisionRunWords.UNBOUND));
            Assert.That(run.SampleLines().Select(line => line.GetProperty("status").GetString()), Is.All.EqualTo(VisionRunWords.OK));
            Assert.That(run.Alarms(), Does.Contain(VisionRunWords.ALARM_NOT_BOUND));
        });
    }

    #endregion
}
