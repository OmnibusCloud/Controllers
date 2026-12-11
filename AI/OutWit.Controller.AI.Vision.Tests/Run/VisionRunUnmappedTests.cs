using System.IO.Compression;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Run;

/// <summary>
/// A frame with an object whose pass index the manifest does not map: Render cannot know it (it labels what it renders),
/// the host does. The frame is excluded from the dataset as <c>index_unmapped</c> and counted; the shard's archive,
/// which a node made and the host never repacks, still holds its image, and the shard's COCO file lists it not.
/// </summary>
[TestFixture]
public sealed class VisionRunUnmappedTests : VisionRunTestBase
{
    #region Constants

    private const int FRAME = 7;

    #endregion

    #region Tests

    [Test]
    public async Task AnUnmappedFrameIsExcludedCountedAndItsImageKeptTest()
    {
        var scenario = new VisionRigScenario
        {
            Nodes = [VisionRigNodeSpec.Honest(), VisionRigNodeSpec.Honest(), VisionRigNodeSpec.Honest()],
            Labels = (frame, platform) => frame == FRAME ? VisionRigFrames.WithUnmapped(VisionRigFrames.Labels(frame, platform)) : VisionRigFrames.Labels(frame, platform)
        };
        var run = await RunAsync(Script("VisionDataset"), scenario, Options(1, 64));
        var sample = run.SampleLines().Single(line => line.GetProperty("frame").GetInt32() == FRAME);
        using var dataset = JsonDocument.Parse(run.Dataset);
        using var report = JsonDocument.Parse(run.Report);
        using var coco = JsonDocument.Parse(run.Shards[0].Coco);
        using var archive = new ZipArchive(new MemoryStream(run.Shards[0].Archive), ZipArchiveMode.Read);

        Assert.Multiple(() =>
        {
            Assert.That(sample.GetProperty("status").GetString(), Is.EqualTo(VisionRunWords.STRUCTURAL));
            Assert.That(sample.GetProperty("structural").GetString(), Is.EqualTo(VisionRunWords.INDEX_UNMAPPED));
            Assert.That(report.RootElement.GetProperty("structural_by_word").GetProperty(VisionRunWords.INDEX_UNMAPPED).GetInt32(), Is.EqualTo(1));
            Assert.That(run.Summary("structural_by_word", VisionRunWords.INDEX_UNMAPPED), Is.EqualTo(1));
            Assert.That(dataset.RootElement.GetProperty("excluded").GetProperty(VisionRunWords.STRUCTURAL).GetInt32(), Is.EqualTo(1));
            Assert.That(dataset.RootElement.GetProperty("images").GetInt32(), Is.EqualTo(63));
            Assert.That(dataset.RootElement.GetProperty("shards")[0].GetProperty("images").GetInt32(), Is.EqualTo(31));
            Assert.That(archive.Entries.Select(entry => entry.FullName), Does.Contain(VisionImageArchiveChecker.EntryName(FRAME)), "the node-made archive is never repacked");
            Assert.That(archive.Entries, Has.Count.EqualTo(32));
            Assert.That(coco.RootElement.GetProperty("images").EnumerateArray().Select(image => image.GetProperty("id").GetInt32()), Does.Not.Contain(FRAME));
            Assert.That(run.Alarms(), Does.Contain(VisionRunWords.ALARM_STRUCTURAL), "one frame of 64 is above 0.5 %");
            Assert.That(run.Summary("lies"), Is.Zero, "a structural failure is no lie");
        });
    }

    #endregion
}
