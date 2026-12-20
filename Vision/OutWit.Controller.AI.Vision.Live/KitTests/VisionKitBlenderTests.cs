using System.Collections;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MemoryPack;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Live.KitTests.Mock;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.AI.Vision.Live.KitTests;

/// <summary>
/// The kit objects-on-plane through the controller's own bundled scripts, with the real Render on in-process nodes and
/// the Blender the Render controller pins: what a run on the test fleet does, on one build server. It leaves what it
/// rendered for the job's checks (check_kit.py, vision-live check) and for the comparison of the operating systems
/// (compare_kit.py):
/// <list type="bullet">
/// <item><c>preflight.json</c>: <c>VisionPreflight</c> of the 10k run's options, which must be runnable with no
/// refusal and no warning;</item>
/// <item><c>preview/</c>: <c>VisionPreview</c> of frames 1..64 (the first 32 frames, no copies), in the folder
/// <c>vision-live</c> writes;</item>
/// <item><c>dataset-64/</c>: <c>VisionDataset</c> of frames 1..64 with every chunk twice, in the same folder;</item>
/// <item><c>rows-0001-0064.jsonl</c>: the rows the dataset took for frames 1..64, as Render wrote them;</item>
/// <item><c>log.txt</c>: the lines Vision and the annotated batch logged.</item>
/// </list>
/// It runs only where the Blender job asks for it: <c>OUTWIT_VISION_KIT_OUT</c> names the folder for the files and
/// <c>OUTWIT_VISION_KIT_BLEND</c> the template make_kit.py built; without them every case is ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class VisionKitBlenderTests
{
    #region Constants

    private const string OUT_VARIABLE = "OUTWIT_VISION_KIT_OUT";

    private const string BLEND_VARIABLE = "OUTWIT_VISION_KIT_BLEND";

    private const int NODES = 3;

    private const string TEMPLATE_FILE = "objects-on-plane.blend";

    private const string MANIFEST_FILE = "manifest.json";

    private static readonly TimeSpan RUN_TIMEOUT = TimeSpan.FromMinutes(40);

    private static readonly JsonSerializerOptions JSON = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    #endregion

    #region Fields

    private string m_out = "";

    private string m_root = "";

    private string m_template = "";

    private string m_manifest = "";

    private VisionKitBlobs m_blobs = null!;

    private VisionKitLog m_log = null!;

    private IWitEngine m_engine = null!;

    #endregion

    #region Setup

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        var outDir = Environment.GetEnvironmentVariable(OUT_VARIABLE);
        var blend = Environment.GetEnvironmentVariable(BLEND_VARIABLE);
        if (string.IsNullOrWhiteSpace(outDir) || string.IsNullOrWhiteSpace(blend))
            Assert.Ignore($"{OUT_VARIABLE} and {BLEND_VARIABLE} are not set: only the Blender job renders the kit.");

        m_out = Path.GetFullPath(outDir!);
        Directory.CreateDirectory(m_out);

        // The template lies in a work folder under the user's home, as a node's copy does: a path of it in any output
        // would carry the user's name too.
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        m_root = Path.Combine(home, $"outwit-vision-kit-{Guid.NewGuid():N}");
        Directory.CreateDirectory(m_root);
        m_template = Path.Combine(m_root, TEMPLATE_FILE);
        File.Copy(blend!, m_template);
        m_manifest = VisionKitPaths.Of($"{VisionKitPaths.KIT}/{MANIFEST_FILE}");

        var modules = VisionKitPaths.Stage(Path.Combine(TestContext.CurrentContext.TestDirectory, "@KitRig"));
        m_blobs = new VisionKitBlobs(Path.Combine(m_root, "blobs"));
        m_log = new VisionKitLog();

        WitEngineNodeSdk.Instance.Reload(useIsolatedContext: false, logger: m_log, moduleFolder: modules,
            configureServices: services => services.AddSingleton<IWitBlobService>(m_blobs));
        var nodes = new VisionKitNodes(WitEngineNodeSdk.Instance, NODES);

        m_engine = WitEngineSdk.Instance;
        m_engine.Reload(useIsolatedContext: false, logger: m_log, moduleFolder: modules, configureServices: services =>
        {
            services.AddSingleton<IWitBlobService>(m_blobs);
            services.AddSingleton<IWitNodesManager>(nodes);
            services.AddSingleton<ILogger>(m_log);
        });
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        if (m_out.Length == 0)
            return;

        var lines = m_log.Lines.Where(line => line.StartsWith("Vision.", StringComparison.Ordinal) || line.StartsWith("Render.FrameBatch.Annotated", StringComparison.Ordinal));
        File.WriteAllLines(Path.Combine(m_out, "log.txt"), lines);
        File.WriteAllText(Path.Combine(m_out, "environment.json"), JsonSerializer.Serialize(new
        {
            root = m_root,
            home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            temp = Path.GetTempPath(),
            machine = Environment.MachineName,
            user = Environment.UserName
        }, JSON));
        try
        {
            Directory.Delete(m_root, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // the runner is thrown away
        }
    }

    #endregion

    #region Tests

    [Test]
    [Order(1)]
    public async Task ThePreflightAcceptsTheKitTest()
    {
        var job = m_engine.Compile(Script("VisionPreflight"));
        var status = await WithTimeout(m_engine.ScheduleAndWaitAsync(job, await SceneAsync(), await ManifestAsync(), Options(1, 10000, VisionOptionsRules.DEFAULT_SAMPLING_RATE, 0)));
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.ToString());

        var preflight = (VisionPreflightData)job.Variables["result"].Value!;
        File.WriteAllText(Path.Combine(m_out, "preflight.json"), JsonSerializer.Serialize(preflight, JSON));
        var template = JsonSerializer.Deserialize<RenderValidateBlendData>((string)job.Variables["inventory"].Value!)!;
        TestContext.Out.WriteLine($"preflight: runnable {preflight.Runnable}, frames {preflight.Frames}, chunks {preflight.Chunks}, copies {preflight.CopiesExpected}, bound {preflight.BytesUpperBound} bytes");

        Assert.Multiple(() =>
        {
            Assert.That(preflight.Runnable, Is.True, string.Join("; ", preflight.Refusals.Select(refusal => $"{refusal.Code}: {refusal.Detail}")));
            Assert.That(preflight.Refusals, Is.Empty);
            Assert.That(template.IsValid, Is.True, $"VisionDataset refuses it otherwise: {string.Join(" ", template.Issues)}");
            Assert.That(template.Warnings, Is.Empty, "Render has nothing to say of the kit: sharp, opaque, no copies");
            Assert.That(preflight.Warnings.Select(warning => warning.Code), Is.Empty, "the frames of the 10k run lie in the scene's range, and no pass_index is shared");
            Assert.That(preflight.Engine, Is.EqualTo("CYCLES"));
            Assert.That(preflight.ViewLayers, Has.Count.EqualTo(1));
            Assert.That(preflight.ScriptedDrivers, Is.Empty, "every driver of the kit is a simple expression");
            Assert.That(preflight.Inventory.Select(entry => (entry.PassIndex, entry.Objects, entry.Hidden)), Is.EqualTo(Enumerable.Range(1, 10).Select(index => (index, 1, 0))));
            Assert.That(preflight.InstancesUnused, Is.Empty);
            Assert.That(preflight.CategoriesUnused, Is.Empty);
            Assert.That(preflight.IndicesUnmapped, Is.Empty);
            Assert.That((preflight.Options.ResolutionX, preflight.Options.ResolutionY, preflight.Options.Samples), Is.EqualTo((320, 240, 32)), "the scene's resolution and samples");
            Assert.That((preflight.Frames, preflight.Chunks, preflight.CopiesExpected), Is.EqualTo((10000, 157, 8)));
        });
    }

    [Test]
    [Order(2)]
    public async Task ThePreviewRendersTheFirst32FramesTest()
    {
        var folder = await RunAsync("VisionPreview", "preview", Options(1, 64, VisionOptionsRules.DEFAULT_SAMPLING_RATE, 0));

        Assert.That(File.Exists(Path.Combine(folder, VisionDocumentWords.DATASET_FILE)), Is.True);
    }

    [Test]
    [Order(3)]
    public async Task TheDatasetOf64FramesWithEveryChunkTwiceTest()
    {
        var folder = await RunAsync("VisionDataset", "dataset-64", Options(1, 64, 1.0, 32), rows: "rows-0001-0064.jsonl");

        Assert.That(File.Exists(Path.Combine(folder, VisionDocumentWords.INTEGRITY_FILE)), Is.True);
    }

    #endregion

    #region Tools

    private async Task<string> RunAsync(string script, string name, VisionOptionsData options, string? rows = null)
    {
        var job = m_engine.Compile(Script(script));
        var started = DateTime.UtcNow;
        var status = await WithTimeout(m_engine.ScheduleAndWaitAsync(job, await SceneAsync(), await ManifestAsync(), options));
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.ToString());
        var seconds = (DateTime.UtcNow - started).TotalSeconds;

        var folder = Path.Combine(m_out, name);
        Directory.CreateDirectory(folder);
        var dataset = ((IEnumerable)job.Variables["dataset"].Value!).Cast<Guid?>().Select(id => id!.Value).ToList();
        var datasetBytes = m_blobs.Read(dataset[0]);
        File.WriteAllBytes(Path.Combine(folder, VisionDocumentWords.DATASET_FILE), datasetBytes);
        using (var document = JsonDocument.Parse(datasetBytes))
        {
            var shards = document.RootElement.GetProperty("shards").EnumerateArray().ToList();
            Assert.That(dataset, Has.Count.EqualTo(1 + 2 * shards.Count), "dataset.json, then an archive and a COCO file a shard");
            for (var i = 0; i < shards.Count; i++)
            {
                m_blobs.CopyTo(dataset[1 + 2 * i], Path.Combine(folder, shards[i].GetProperty("images_file").GetString()!));
                m_blobs.CopyTo(dataset[2 + 2 * i], Path.Combine(folder, shards[i].GetProperty("annotations_file").GetString()!));
            }
        }

        foreach (var (variable, file) in new[]
                 {
                     ("samples", VisionDocumentWords.SAMPLES_FILE), ("report", VisionDocumentWords.REPORT_FILE),
                     ("integrity", VisionDocumentWords.INTEGRITY_FILE), ("provenance", VisionDocumentWords.PROVENANCE_FILE)
                 })
            m_blobs.CopyTo((Guid)job.Variables[variable].Value!, Path.Combine(folder, file));

        if (rows != null)
        {
            var ledger = MemoryPackSerializer.Deserialize<VisionLedgerData>(m_blobs.Read((Guid)job.Variables["ledger"].Value!))!;
            using var output = File.Create(Path.Combine(m_out, rows));
            foreach (var chunk in VisionDocuments.Shards(ledger))
                output.Write(m_blobs.Read(chunk.AnnotationsBlobId));
        }

        File.WriteAllText(Path.Combine(folder, "run.json"), JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["schema"] = "vision-live-run/1",
            ["script"] = script,
            ["options"] = options,
            ["template"] = Described(m_template),
            ["manifest"] = Described(m_manifest),
            ["images"] = "all",
            ["seconds"] = Math.Round(seconds, 1)
        }, JSON));
        TestContext.Out.WriteLine($"{script} {name}: completed in {seconds:F1} s, {dataset.Count / 2} shard(s)");
        return folder;
    }

    private static VisionOptionsData Options(int first, int last, double rate, int batchSize)
    {
        return new VisionOptionsData { FirstFrame = first, LastFrame = last, SamplingRate = rate, BatchSize = batchSize };
    }

    private async Task<RenderSceneRefData> SceneAsync()
    {
        return new RenderSceneRefData { BlendBlobId = await m_blobs.UploadFileAsync(m_template) };
    }

    private async Task<Guid> ManifestAsync()
    {
        return await m_blobs.UploadFileAsync(m_manifest);
    }

    private static string Script(string name)
    {
        return File.ReadAllText(VisionKitPaths.Of($"{VisionKitPaths.SCRIPTS}/{name}.wit"), Encoding.UTF8);
    }

    private static Dictionary<string, object> Described(string path)
    {
        using var stream = File.OpenRead(path);
        return new Dictionary<string, object>
        {
            ["file"] = Path.GetFileName(path),
            ["bytes"] = stream.Length,
            ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(stream))
        };
    }

    private static async Task<T> WithTimeout<T>(Task<T> run)
    {
        var finished = await Task.WhenAny(run, Task.Delay(RUN_TIMEOUT));
        Assert.That(finished, Is.SameAs(run), $"no end within {RUN_TIMEOUT.TotalMinutes:0} minutes");
        return await run;
    }

    #endregion
}
