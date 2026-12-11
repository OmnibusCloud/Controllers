using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.AI.Vision.Tests.Documents;
using OutWit.Controller.AI.Vision.Tests.Mock;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Run;

/// <summary>
/// The activities around a run, through the engine: the preflight of a template's inventory as <c>Render.ValidateBlend</c>
/// writes it (a node activity, which needs Blender, so the rig hands its text in), the capabilities document, and the
/// three bundled scripts compiled by the host with every module they call. Every job's variables are held to being kept
/// by a server.
/// </summary>
[TestFixture]
public sealed class VisionRunPreflightTests : VisionRunTestBase
{
    #region Constants

    private const string PREFLIGHT = "Job:VisionPreflightOf(String:inventory, Blob:manifest, VisionOptions:opts) { VisionPreflight:result = Vision.Preflight(inventory, manifest, opts); }";

    private const string CAPABILITIES = "Job:VisionCapabilitiesOf() { Blob:capabilities = Vision.Capabilities(); }";

    #endregion

    #region Tests

    [TestCase("VisionDataset")]
    [TestCase("VisionPreview")]
    [TestCase("VisionPreflight")]
    public void TheHostCompilesEveryBundledScriptTest(string name)
    {
        Assert.DoesNotThrow(() => Engine.Compile(Script(name)));
    }

    [Test]
    public async Task ThePreflightOfARunnableTemplateTest()
    {
        var preflight = await PreflightAsync(Inventory("CYCLES"));

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.True, string.Join("; ", preflight.Refusals.Select(refusal => refusal.Code)));
            Assert.That(preflight.Inventory.Select(entry => entry.PassIndex), Is.EqualTo(Enumerable.Range(1, 22)));
            Assert.That(preflight.Frames, Is.EqualTo(64));
            Assert.That(preflight.Chunks, Is.EqualTo(2));
            Assert.That(preflight.CopiesExpected, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ThePreflightRefusesWithItsWordsTest()
    {
        var preflight = await PreflightAsync(Inventory("BLENDER_EEVEE_NEXT"));

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.False);
            Assert.That(preflight.Refusals.Select(refusal => refusal.Code), Does.Contain(VisionPreflightWords.ENGINE_NOT_CYCLES));
        });
    }

    [Test]
    public async Task ThePreflightReadsTheScenesSettingsFromTheInventorysTextTest()
    {
        var options = Options(1, 64);
        options.ResolutionX = 0;
        options.ResolutionY = 0;
        options.Samples = 0;

        var preflight = await PreflightAsync(Inventory("CYCLES", scene: true), options);

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.True, string.Join("; ", preflight.Refusals.Select(refusal => refusal.Code)));
            Assert.That((preflight.Options.ResolutionX, preflight.Options.ResolutionY, preflight.Options.Samples), Is.EqualTo((320, 240, 32)), "640x480 at 50 %, 32 samples");
            Assert.That(preflight.Warnings.Select(warning => warning.Code), Is.EqualTo(new[] { VisionPreflightWords.FRAMES_OUTSIDE_SCENE }), "frames 49 to 64 are past the scene's 1 to 48");
        });
    }

    [Test]
    public async Task TheCapabilitiesAreItsDocumentTest()
    {
        var job = Engine.Compile(CAPABILITIES);
        var status = await Engine.ScheduleAndWaitAsync(job);
        VisionJobSnapshot.AssertKept(job.Variables);
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.ToString());

        var bytes = Blobs.Read((Guid)job.Variables["capabilities"].Value!);
        using var document = JsonDocument.Parse(bytes);
        Assert.Multiple(() =>
        {
            Assert.That(VisionSchemaCheck.IsValid(VisionSchemaTests.Schema("vision-capabilities.schema.json"), document.RootElement), Is.True);
            Assert.That(bytes, Is.EqualTo(VisionCapabilitiesWriter.Write("1.0.0")), "the controller's version");
        });
    }

    #endregion

    #region Tools

    private async Task<VisionPreflightData> PreflightAsync(string inventory, VisionOptionsData? options = null)
    {
        var manifest = await Blobs.UploadBytesAsync(VisionManifestWriter.Write(VisionRigFrames.Manifest()), "manifest.json");
        var job = Engine.Compile(PREFLIGHT);
        var status = await Engine.ScheduleAndWaitAsync(job, inventory, manifest, options ?? Options(1, 64));
        VisionJobSnapshot.AssertKept(job.Variables);
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.ToString());

        return (VisionPreflightData)job.Variables["result"].Value!;
    }

    /// <summary>
    /// A scene's inventory as <c>Render.ValidateBlend</c> writes it: its data as JSON, with System.Text.Json's defaults; with the
    /// scene's settings (frames 1 to 48, 640x480 at 50 %, 32 Cycles samples) as Render writes them from 1.24.0 on, or without them.
    /// </summary>
    private static string Inventory(string engine, bool scene = false)
    {
        var inventory = new RenderValidateBlendData
        {
            IsValid = true,
            SceneEngine = engine,
            RenderedViewLayers = ["ViewLayer"],
            Objects = [.. Enumerable.Range(1, 22).Select(pass => new RenderObjectPassIndexData { Name = $"Object.{pass:D3}", Type = "MESH", PassIndex = pass })]
        };

        if (scene)
        {
            inventory.FrameStart = 1;
            inventory.FrameEnd = 48;
            inventory.FrameStep = 1;
            inventory.ResolutionX = 640;
            inventory.ResolutionY = 480;
            inventory.ResolutionPercentage = 50;
            inventory.CyclesSamples = 32;
        }

        return JsonSerializer.Serialize(inventory);
    }

    #endregion
}
