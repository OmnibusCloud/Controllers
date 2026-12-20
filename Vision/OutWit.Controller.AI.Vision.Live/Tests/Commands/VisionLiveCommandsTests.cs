using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using OutWit.Controller.AI.Vision.Live.Tests.Mock;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Live.Tests.Commands;

/// <summary>
/// The verbs that talk to a server, driven through one in memory: what is refused before anything is sent, what is
/// uploaded and submitted, that everything a run makes is fetched by blob (only blob ids are taken as the job's values),
/// which archives come for each <c>--images</c>, and that the folder is then held as <c>check</c> holds it.
/// </summary>
[TestFixture]
public sealed class VisionLiveCommandsTests
{
    #region Fields

    private string m_template = "";

    private string m_manifest = "";

    #endregion

    #region Setup

    [SetUp]
    public void SetUp()
    {
        var folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "inputs", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        m_template = Path.Combine(folder, "objects-on-plane.blend");
        File.WriteAllBytes(m_template, [0x42, 0x4C, 0x45, 0x4E, 0x44, 0x45, 0x52]);
        m_manifest = Path.Combine(folder, "manifest.json");
    }

    #endregion

    #region Preflight Tests

    [Test]
    public async Task ThePreflightSaysWhatRenderSaysOfTheTemplateTest()
    {
        var sound = await PreflightAsync(new RenderValidateBlendData { IsValid = true, Warnings = ["Camera 'Lens' has depth of field"] });
        var broken = await PreflightAsync(new RenderValidateBlendData { IsValid = false, Issues = ["Image dependency 'Wood' is missing at 'wood.png'."] });
        var silent = await PreflightAsync(null);

        Assert.Multiple(() =>
        {
            Assert.That(sound.Code, Is.Zero);
            Assert.That(sound.Output, Does.Contain("warning: Camera 'Lens' has depth of field").And.Contain("result   : OK"));
            Assert.That(broken.Code, Is.EqualTo(1), "runnable by the preflight's words, and VisionDataset would refuse it");
            Assert.That(broken.Output, Does.Contain("runnable : False").And.Contain("Image dependency 'Wood' is missing at 'wood.png'."));
            Assert.That(silent.Code, Is.Zero);
            Assert.That(silent.Output, Does.Contain("was not read"));
        });
    }

    #endregion

    #region Run Tests

    [Test]
    public async Task ADatasetIsUploadedSubmittedFetchedAndHeldTest()
    {
        var server = new VisionLiveServerFake(Served("clean"));
        var folder = Out();

        var (code, output) = await VisionLiveConsole.RunAsync(["dataset", m_template, m_manifest, "--first", "1", "--last", "64", "--batch", "32", "--out", folder], server);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(0));
            Assert.That(server.Uploaded, Is.EqualTo(new[] { "objects-on-plane.blend", "manifest.json" }));
            Assert.That(server.Submitted.Single().Script, Is.EqualTo("VisionDataset"));
            Assert.That(server.Submitted.Single().Parameters[0], Is.TypeOf<RenderSceneRefData>());
            Assert.That(server.Submitted.Single().Parameters[1], Is.TypeOf<Guid>());
            Assert.That(((VisionOptionsData)server.Submitted.Single().Parameters[2]!).LastFrame, Is.EqualTo(64));
            Assert.That(output, Does.Contain("VisionDataset submitted: job"));
            Assert.That(Directory.GetFiles(folder).Select(Path.GetFileName).Order(), Is.EqualTo(new[]
            {
                "dataset.json", "integrity.json", "provenance.json", "report.json", "run.json", "samples.jsonl", "shard-00000.json", "shard-00000.zip",
                "shard-00001.json", "shard-00001.zip"
            }));
            Assert.That(output, Does.Contain("result   : OK"));
        });
    }

    [Test]
    public async Task OnlyTheSampledArchivesComeWithImagesSampleTest()
    {
        var server = new VisionLiveServerFake(Served("clean"));
        var folder = Out();

        var (code, _) = await VisionLiveConsole.RunAsync(["dataset", m_template, m_manifest, "--first", "1", "--last", "64", "--out", folder, "--images", "sample", "--sample", "1"], server);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(0));
            Assert.That(Directory.GetFiles(folder, "*.zip").Select(Path.GetFileName), Is.EqualTo(new[] { "shard-00000.zip" }));
            Assert.That(Directory.GetFiles(folder, "shard-*.json"), Has.Length.EqualTo(2), "every COCO file comes");
        });
    }

    [Test]
    public async Task NoArchiveComesWithImagesNoneTest()
    {
        var server = new VisionLiveServerFake(Served("clean"));
        var folder = Out();

        var (code, output) = await VisionLiveConsole.RunAsync(["dataset", m_template, m_manifest, "--first", "1", "--last", "64", "--out", folder, "--images", "none"], server);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(0));
            Assert.That(Directory.GetFiles(folder, "*.zip"), Is.Empty);
            Assert.That(output, Does.Contain("archives           0 of 2 in the folder"));
        });
    }

    [Test]
    public async Task APreviewSubmitsVisionPreviewTest()
    {
        var server = new VisionLiveServerFake(Served("clean"));

        var (_, output) = await VisionLiveConsole.RunAsync(["preview", m_template, m_manifest, "--out", Out()], server);

        Assert.Multiple(() =>
        {
            Assert.That(server.Submitted.Single().Script, Is.EqualTo("VisionPreview"));
            Assert.That(((VisionOptionsData)server.Submitted.Single().Parameters[2]!).FirstFrame, Is.EqualTo(1));
            Assert.That(output, Does.Contain("VisionPreview submitted: job"));
        });
    }

    [Test]
    public async Task AFetchTakesOnlyAPreviewOrADatasetTest()
    {
        var server = new VisionLiveServerFake(Served("clean")) { OpenedScript = "ProofRun" };

        var (code, output) = await VisionLiveConsole.RunAsync(["fetch", Guid.NewGuid().ToString(), "--out", Out()], server);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(2));
            Assert.That(output, Does.Contain("runs ProofRun, not VisionPreview or VisionDataset"));
            Assert.That(server.Downloaded, Is.Empty);
        });
    }

    #endregion

    #region Refusal Tests

    [Test]
    public async Task OptionsOutOfTheControllersRangesAreRefusedBeforeAnythingIsSentTest()
    {
        var server = new VisionLiveServerFake(Served("clean"));

        var (code, output) = await VisionLiveConsole.RunAsync(["dataset", m_template, m_manifest, "--first", "1", "--last", "64", "--rate", "2", "--out", Out()], server);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(2));
            Assert.That(output, Does.Contain("sampling_rate"));
            Assert.That(server.Uploaded, Is.Empty);
            Assert.That(server.Submitted, Is.Empty);
        });
    }

    [Test]
    public async Task AManifestTheModelRefusesIsRefusedBeforeAnythingIsSentTest()
    {
        var server = new VisionLiveServerFake(Served("clean"));
        File.WriteAllText(m_manifest, """{"schema": "vision-manifest/1", "name": "x", "categories": [], "instances": []}""");

        var (code, output) = await VisionLiveConsole.RunAsync(["dataset", m_template, m_manifest, "--first", "1", "--last", "64", "--out", Out()], server);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(2));
            Assert.That(output, Does.Contain("refused by the model's reader (categories)"));
            Assert.That(server.Uploaded, Is.Empty);
        });
    }

    [Test]
    public async Task AFolderThatHoldsAnotherRunIsRefusedBeforeAnythingIsSentTest()
    {
        var server = new VisionLiveServerFake(Served("clean"));

        var (code, output) = await VisionLiveConsole.RunAsync(["dataset", m_template, m_manifest, "--first", "1", "--last", "64", "--out", VisionLiveFixtures.Run("clean")], server);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(2));
            Assert.That(output, Does.Contain("of another run"));
            Assert.That(server.Submitted, Is.Empty);
        });
    }

    #endregion

    #region Tools

    private async Task<(int Code, string Output)> PreflightAsync(RenderValidateBlendData? template)
    {
        var server = new VisionLiveServerFake(Served("clean"));
        server.Variables["result"] = new VisionPreflightData { Runnable = true };
        server.Variables["inventory"] = template == null ? null : JsonSerializer.Serialize(template);
        var (code, output) = await VisionLiveConsole.RunAsync(["preflight", m_template, m_manifest, "--first", "1", "--last", "64"], server);
        return (code, output);
    }

    /// <summary>
    /// A golden run with archives, served as the run of the test's inputs: its provenance names the template's and the
    /// manifest's digests, and the manifest is the one its COCO files label by.
    /// </summary>
    private string Served(string name)
    {
        var run = VisionLiveFixtures.Run(name, archives: true);
        var coco = JsonNode.Parse(File.ReadAllText(Path.Combine(run, "shard-00000.json")))!;
        var instances = Directory.GetFiles(run, "shard-*.json")
            .SelectMany(file => JsonNode.Parse(File.ReadAllText(file))!["annotations"]!.AsArray())
            .Select(annotation => (Pass: annotation!["pass_index"]!.GetValue<int>(), Category: annotation["category_id"]!.GetValue<int>()))
            .Distinct().OrderBy(item => item.Pass).ToList();
        var manifest = new JsonObject
        {
            ["schema"] = VisionDocumentWords.MANIFEST,
            ["name"] = JsonNode.Parse(File.ReadAllText(Path.Combine(run, "dataset.json")))!["name"]!.GetValue<string>(),
            ["categories"] = coco["categories"]!.DeepClone(),
            ["instances"] = new JsonArray([.. instances.Select(item => (JsonNode)new JsonObject { ["pass_index"] = item.Pass, ["category_id"] = item.Category })])
        };
        File.WriteAllText(m_manifest, manifest.ToJsonString());
        VisionLiveFixtures.Change(run, VisionDocumentWords.PROVENANCE_FILE, provenance =>
        {
            provenance["template_sha256"] = Sha256(m_template);
            provenance["manifest_sha256"] = Sha256(m_manifest);
        });
        return run;
    }

    private static string Out()
    {
        return Path.Combine(TestContext.CurrentContext.WorkDirectory, "out", Guid.NewGuid().ToString("N"));
    }

    private static string Sha256(string path)
    {
        return Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
    }

    #endregion
}
