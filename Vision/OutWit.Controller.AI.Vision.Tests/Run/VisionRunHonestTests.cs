using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Run;

/// <summary>
/// VisionDataset and VisionPreview on honest nodes: both end green, every document is written by the real activities
/// and holds to its schema (the base holds that), and the dataset is the frames as the nodes rendered them.
/// </summary>
[TestFixture]
public sealed class VisionRunHonestTests : VisionRunTestBase
{
    #region Dataset Tests

    [Test]
    public async Task TheDatasetOfHonestNodesTest()
    {
        var run = await RunAsync(Script("VisionDataset"), VisionRigScenario.Honest(0, 0, 0), Options(1, 64));
        var honest = HonestDigests(1, 64);
        var samples = run.SampleLines();
        using var provenance = JsonDocument.Parse(run.Provenance);
        var versions = provenance.RootElement.GetProperty("versions");

        Assert.Multiple(() =>
        {
            Assert.That(samples.Select(line => line.GetProperty("frame").GetInt32()), Is.EqualTo(Enumerable.Range(1, 64)));
            Assert.That(samples.Select(line => line.GetProperty("status").GetString()), Is.All.EqualTo(VisionRunWords.OK));
            Assert.That(samples.ToDictionary(line => line.GetProperty("frame").GetInt32(), line => line.GetProperty("label_digest").GetString()), Is.EqualTo(honest));

            Assert.That(run.Summary("chunks"), Is.EqualTo(2));
            Assert.That(run.Summary("compared"), Is.EqualTo(1), "5 % of two chunks is one chunk, rendered twice");
            Assert.That(run.Summary("agreements"), Is.EqualTo(1));
            Assert.That(run.Summary("agreements_within_tolerance"), Is.Zero, "one platform: equal digests");
            Assert.That(run.Summary("disputes"), Is.Zero);
            Assert.That(run.Summary("lies"), Is.Zero);
            Assert.That(run.Summary("repairs"), Is.Zero);
            Assert.That(run.SummaryText("binding"), Is.EqualTo(VisionRunWords.BOUND));
            Assert.That(run.SummaryText("sampling"), Is.EqualTo(VisionRunWords.AS_ASKED));
            Assert.That(run.Summary("results_bound"), Is.EqualTo(3));
            Assert.That(run.FanOut(VisionRunWords.MAIN), Is.EqualTo((2L, 2L, 1L, 1L, 0L)));
            Assert.That(run.FanOut(VisionRunWords.REPAIR), Is.EqualTo((0L, 2L, 0L, 0L, 0L)));
            Assert.That(run.FanOut(VisionRunWords.DISPUTE), Is.EqualTo((0L, 3L, 0L, 0L, 0L)));
            Assert.That(run.Alarms(), Is.Empty);

            Assert.That(run.Ledger.Chunks.Select(chunk => chunk.Assurance).Order(), Is.EqualTo(new[] { VisionRunWords.AGREED, VisionRunWords.ONE_COPY }));
            Assert.That(run.Ledger.Chunks.Single(chunk => chunk.Assurance == VisionRunWords.AGREED).Agreement, Is.EqualTo(VisionRowComparison.DIGEST));
            Assert.That(run.Shards, Has.Count.EqualTo(2));

            Assert.That(versions.GetProperty("vision").GetString(), Is.EqualTo("1.0.3"));
            Assert.That(versions.GetProperty("vision_model").GetString(), Is.EqualTo("1.0.3"));
            Assert.That(versions.GetProperty("render").GetString(), Is.EqualTo(VisionTestPaths.VersionOf("Render/OutWit.Controller.Render")));
            Assert.That(versions.GetProperty("render_model").GetString(), Is.EqualTo(VisionTestPaths.VersionOf("Render/OutWit.Controller.Render.Model")));
            Assert.That(versions.GetProperty("grid").GetString(), Is.EqualTo(VisionTestPaths.VersionOf("Grid/OutWit.Controller.Grid")));
            Assert.That(provenance.RootElement.GetProperty("blender").GetProperty("asset_release").GetString(), Does.StartWith("render-v"), "the release Render's module names");
            Assert.That(provenance.RootElement.GetProperty("blender").GetProperty("versions").EnumerateArray().Select(item => item.GetString()),
                Is.EqualTo(new[] { VisionRigFrames.BLENDER }));
        });
    }

    [Test]
    public async Task ARunThatLeavesTheResolutionAndTheSamplesToTheSceneSaysWhatItUsedTest()
    {
        var options = Options(1, 64);
        options.ResolutionX = options.ResolutionY = options.Samples = 0;

        var run = await RunAsync(Script("VisionDataset"), VisionRigScenario.Honest(0, 0, 0), options);
        using var report = JsonDocument.Parse(run.Report);
        using var provenance = JsonDocument.Parse(run.Provenance);
        (long, long, long) Of(JsonElement element) => (element.GetProperty("resolutionX").GetInt64(), element.GetProperty("resolutionY").GetInt64(), element.GetProperty("samples").GetInt64());
        var used = ((long)VisionRigFrames.SIDE, (long)VisionRigFrames.SIDE, (long)VisionRigFrames.SCENE_SAMPLES);

        Assert.Multiple(() =>
        {
            Assert.That(run.Ledger.Options.Samples, Is.Zero, "the ledger keeps the options as asked");
            Assert.That(run.Ledger.SceneSamples, Is.EqualTo(VisionRigFrames.SCENE_SAMPLES), "the samples the inventory says the scene sets");
            Assert.That(Of(report.RootElement.GetProperty("options")), Is.EqualTo(used), "the report says the resolution its frames have and the scene's samples");
            Assert.That(Of(provenance.RootElement.GetProperty("options")), Is.EqualTo(used));
            Assert.That(Of(provenance.RootElement.GetProperty("render_options")), Is.EqualTo(used));
        });
    }

    [Test]
    public async Task SamplesTheOptionsSetAreTheOnesTheDocumentsSayTest()
    {
        var run = await RunAsync(Script("VisionDataset"), VisionRigScenario.Honest(0, 0, 0), Options(1, 64));
        using var provenance = JsonDocument.Parse(run.Provenance);

        Assert.Multiple(() =>
        {
            Assert.That(run.Ledger.SceneSamples, Is.Zero, "the options set the samples: the scene's are not the run's");
            Assert.That(provenance.RootElement.GetProperty("options").GetProperty("samples").GetInt32(), Is.EqualTo(16));
            Assert.That(provenance.RootElement.GetProperty("render_options").GetProperty("samples").GetInt32(), Is.EqualTo(16));
        });
    }

    #endregion

    #region Preview Tests

    [Test]
    public async Task ThePreviewOfHonestNodesTest()
    {
        var run = await RunAsync(Script("VisionPreview"), VisionRigScenario.Honest(0, 0, 0), Options(1, 640, batchSize: 64));
        var samples = run.SampleLines();

        Assert.Multiple(() =>
        {
            Assert.That(samples.Select(line => line.GetProperty("frame").GetInt32()), Is.EqualTo(Enumerable.Range(1, 32)), "the first 32 frames");
            Assert.That(samples.Select(line => line.GetProperty("assurance").GetString()), Is.All.EqualTo(VisionRunWords.ONE_COPY));
            Assert.That(run.Summary("chunks"), Is.EqualTo(4), "chunks of 8");
            Assert.That(run.Summary("compared"), Is.Zero);
            Assert.That(run.SummaryText("sampling"), Is.EqualTo(VisionRunWords.NONE));
            Assert.That(run.FanOut(VisionRunWords.MAIN), Is.EqualTo((4L, 2L, 0L, 0L, 0L)));
            Assert.That(run.Alarms(), Is.Empty, "a preview asks for no copies: neither not_bound nor sampling_short");
            Assert.That(run.Ledger.Options.SamplingRate, Is.Zero);
            Assert.That(run.Ledger.Options.BatchSize, Is.EqualTo(VisionOptionsRules.PREVIEW_BATCH_SIZE));
            Assert.That(run.Ledger.Options.Preview, Is.True, "Vision.Preview flagged the options every later activity took");
            Assert.That(run.Ledger.RenderOptions.BatchSize, Is.EqualTo(VisionOptionsRules.PREVIEW_BATCH_SIZE));
            Assert.That(run.Shards, Has.Count.EqualTo(4));
            using var report = JsonDocument.Parse(run.Report);
            Assert.That(report.RootElement.GetProperty("options").GetProperty("preview").GetBoolean(), Is.True, "the report says the run was a preview");
        });
    }

    #endregion
}
