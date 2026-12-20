using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Tests.Mock;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Tests.Run;

/// <summary>
/// VisionDataset held to its template before anything is rendered: one run for every word the preflight refuses with,
/// one for what Render says keeps the scene from rendering, one for a template that is not packed, and the two sizes a
/// run may be too large in. Each ends failed with no frame asked for, and says why. What only warns does not end a run
/// and stands in its log; a script of an earlier Vision.Scripts, which does not give the template, runs as before.
/// </summary>
[TestFixture]
public sealed class VisionRunTemplateTests : VisionRunTestBase
{
    #region Constants

    private const string MISSING_TEXTURE = "Missing texture: wood.png";

    private const string LABELS_WARNING = "Camera: depth of field is on";

    #endregion

    #region Setup

    [TearDown]
    public void TearDown()
    {
        Blobs.StorageRoom = 0;
        Blobs.Fleeting = false;
    }

    #endregion

    #region Refusal Tests

    [TestCaseSource(nameof(Refusals))]
    public async Task EveryRefusalOfThePreflightEndsTheRunTest(string word, Action<RenderValidateBlendData> scene, Action<VisionOptionsData> change)
    {
        var options = Options(1, 64);
        change(options);

        var said = await RefusedAsync(Inventory(scene), options);

        Assert.That(said, Does.Contain($"{word}: "));
    }

    [Test]
    public async Task AManifestThatIsNoneEndsTheRunTest()
    {
        var manifest = VisionRigFrames.Manifest();
        manifest.Instances.Add((VisionInstanceData)manifest.Instances[0].Clone());

        var said = await RefusedAsync(VisionRigFrames.Inventory(), Options(1, 64), manifest);

        Assert.That(said, Does.Contain("The manifest is refused"));
    }

    [Test]
    public void EveryWordOfThePreflightHasItsRunTest()
    {
        Assert.That(Refusals().Select(item => (string)item.Arguments[0]!).Append(VisionPreflightWords.MANIFEST_INVALID).Distinct(),
            Is.EquivalentTo(VisionPreflightWords.REFUSALS));
    }

    [Test]
    public async Task ATemplateThatDoesNotRenderAsItIsEndsTheRunInRendersWordsTest()
    {
        var said = await RefusedAsync(Inventory(scene =>
        {
            scene.IsValid = false;
            scene.Issues.Add(MISSING_TEXTURE);
        }), Options(1, 64));

        Assert.That(said, Does.Contain(MISSING_TEXTURE));
    }

    [Test]
    public async Task ATemplateWithFilesBesideItEndsTheRunTest()
    {
        var scene = new RenderSceneRefData { AttachedFiles = [new RenderSceneAttachmentRefData { RelativePath = "textures/wood.png", BlobId = Guid.NewGuid() }] };

        var said = await RefusedAsync(VisionRigFrames.Inventory(), Options(1, 64), scene: scene);

        Assert.Multiple(() =>
        {
            Assert.That(said, Does.Contain("The template is not packed"));
            Assert.That(said, Does.Not.Contain("wood.png"), "counted, not named");
        });
    }

    [Test]
    public async Task ARunTheServerHasNoRoomForEndsBeforeItRendersTest()
    {
        var options = Options(1, 64);
        Blobs.StorageRoom = VisionOptionsRules.StorageUpperBound(VisionOptionsRules.Resolve(options)) - 1;

        var said = await RefusedAsync(VisionRigFrames.Inventory(), options);

        Assert.That(said, Does.Contain($"the server gives a job {Blobs.StorageRoom}"));
    }

    [Test]
    public async Task MoreFramesOfObjectsThanAHostKeepsEndTheRunTest()
    {
        const int OBJECTS = 1500;
        var manifest = VisionRigFrames.Manifest();
        manifest.Instances = [.. Enumerable.Range(1, OBJECTS).Select(pass => new VisionInstanceData { PassIndex = pass, CategoryId = manifest.Categories[pass % manifest.Categories.Count].Id })];
        var inventory = Inventory(scene => scene.Objects = [.. Enumerable.Range(1, OBJECTS).Select(pass => new RenderObjectPassIndexData { Name = $"Object.{pass}", Type = "MESH", PassIndex = pass })]);

        var said = await RefusedAsync(inventory, Options(1, 100_000), manifest);

        Assert.That(said, Does.Contain($"at most {VisionOptionsRules.MAX_FRAME_OBJECTS / OBJECTS} frames of them a run"));
    }

    #endregion

    #region Run Tests

    [Test]
    public async Task WhatOnlyWarnsStandsInTheLogTest()
    {
        var scenario = new VisionRigScenario
        {
            Nodes = VisionRigScenario.Honest(0, 0, 0).Nodes,
            Inventory = Inventory(scene =>
            {
                scene.FrameEnd = 48;
                scene.Warnings.Add(LABELS_WARNING);
            })
        };

        await RunAsync(Script("VisionDataset"), scenario, Options(1, 64));

        Assert.Multiple(() =>
        {
            Assert.That(Log.Problems(), Has.Some.Contains(VisionPreflightWords.FRAMES_OUTSIDE_SCENE));
            Assert.That(Log.Problems(), Has.Some.Contains(LABELS_WARNING));
        });
    }

    [Test]
    public async Task AScriptThatDoesNotGiveTheTemplateRunsAsBeforeTest()
    {
        var earlier = Script("VisionDataset").Replace("Vision.RenderOptions(manifest, opts, inventory, scene)", "Vision.RenderOptions(manifest, opts)", StringComparison.Ordinal);
        Assert.That(earlier, Is.Not.EqualTo(Script("VisionDataset")));

        var run = await RunAsync(earlier, VisionRigScenario.Honest(0, 0, 0), Options(1, 64));

        Assert.That(run.SampleLines(), Has.Count.EqualTo(64));
    }

    [Test]
    public async Task ARunThatOutlivesTheServersTemporaryCopiesIsTheSameRunTest()
    {
        Blobs.Fleeting = true;

        var run = await RunAsync(Script("VisionDataset"), VisionRigScenario.Honest(0, 0, 0), Options(1, 64, rate: 1));

        Assert.Multiple(() =>
        {
            Assert.That(run.Summary("rejected_results"), Is.Zero);
            Assert.That(run.Summary("compared"), Is.EqualTo(2), "both chunks were read again to compare their copies");
            Assert.That(run.SampleLines().ToDictionary(line => line.GetProperty("frame").GetInt32(), line => line.GetProperty("label_digest").GetString()),
                Is.EqualTo(HonestDigests(1, 64)));
        });
    }

    #endregion

    #region Tools

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return Refusal(VisionPreflightWords.ENGINE_NOT_CYCLES, scene => scene.SceneEngine = "BLENDER_EEVEE");
        yield return Refusal(VisionPreflightWords.VIEW_LAYERS, scene => scene.RenderedViewLayers.Add("Second"));
        yield return Refusal(VisionPreflightWords.SCRIPTED_DRIVER, scene => scene.ScriptedDrivers.Add("location"));
        yield return Refusal(VisionPreflightWords.INDEX_UNMAPPED, scene => scene.Objects.Add(new RenderObjectPassIndexData { Name = "Lamp", Type = "MESH", PassIndex = 999 }));
        yield return Refusal(VisionPreflightWords.CATEGORY_UNUSED, scene => scene.Objects.RemoveAt(0));
        yield return Refusal(VisionPreflightWords.RESOLUTION, scene => (scene.ResolutionX, scene.ResolutionY) = (4096, 4096), options => options.ResolutionX = options.ResolutionY = 0);
        yield return Refusal(VisionPreflightWords.SAMPLES, scene => scene.CyclesSamples = 8192, options => options.Samples = 0);
        yield return Refusal(VisionPreflightWords.FRAMES, options: options => options.LastFrame = 100_001);
        yield return Refusal(VisionPreflightWords.SAMPLING_RATE, options: options => options.SamplingRate = 0.001);
        yield return Refusal(VisionPreflightWords.BATCH_SIZE, options: options => options.BatchSize = 100);
    }

    private static TestCaseData Refusal(string word, Action<RenderValidateBlendData>? scene = null, Action<VisionOptionsData>? options = null)
    {
        return new TestCaseData(word, scene ?? (_ => { }), options ?? (_ => { })).SetArgDisplayNames(word);
    }

    private static string Inventory(Action<RenderValidateBlendData> change)
    {
        var inventory = JsonSerializer.Deserialize<RenderValidateBlendData>(VisionRigFrames.Inventory())!;
        change(inventory);
        return JsonSerializer.Serialize(inventory);
    }

    #endregion
}
