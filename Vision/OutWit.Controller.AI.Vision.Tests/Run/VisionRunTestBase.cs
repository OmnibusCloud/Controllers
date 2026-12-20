using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.AI.Vision.Tests.Documents;
using OutWit.Controller.AI.Vision.Tests.Mock;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.AI.Vision.Tests.Run;

/// <summary>
/// The bundled scripts through the engine with in-process nodes: the engine SDK host with the modules a run needs (the
/// real Vision, Render, Grid and Variables, <see cref="VisionRigModules"/>), three in-process nodes of their own ids
/// (<see cref="VisionRigNodes"/>) whose node engine runs the rig's stand-in of <c>Render.FrameBatch.Annotated</c>
/// (<see cref="VisionRenderNodeModule"/>), and a blob store of files shared by the host and the nodes. When a job ends,
/// every variable of it is held to being kept by a server as it is (<see cref="VisionJobSnapshot"/>), every document
/// it wrote to its closed schema and to naming nothing of a machine, and its COCO files and archives are written for
/// the build server's Python step. The documents are held together by the Model's validator as well.
/// </summary>
[NonParallelizable]
public abstract class VisionRunTestBase
{
    #region Constants

    /// <summary>The rig's nodes: enough for two copies on different machines and a dispute on three.</summary>
    protected const int NODES = 3;

    private const string SCRIPTS = "Vision/OutWit.Controller.AI.Vision/Scripts";

    private const string TEMPLATE = "the template of the rig: its nodes render from fixtures";

    /// <summary>
    /// The activity of a script that asks for the template's inventory: the SDK host runs a top-level activity
    /// in-process, and this one opens the template in Blender, so the rig's own answers in its place
    /// (<see cref="WitActivityAdapterRigValidateBlend"/>). Every other word of the script runs as it is bundled.
    /// </summary>
    private const string VALIDATE = "Render.ValidateBlend(";

    private const string RIG_VALIDATE = "Rig.ValidateBlend(";

    #endregion

    #region Fields

    private string m_storagePath = null!;

    #endregion

    #region Setup

    [OneTimeSetUp]
    public void RunSetUp()
    {
        var (host, node) = VisionRigModules.Stage(GetType().Name);

        m_storagePath = Path.Combine(Path.GetTempPath(), $"witai_vision_run_{Guid.NewGuid():N}");
        Blobs = new VisionTestBlobService(Path.Combine(m_storagePath, "blobs"));
        Nodes = new VisionRigNodes(WitEngineNodeSdk.Instance, Blobs, NODES);

        // The host first: the nodes' stand-in serves the activity type of the host's Render.
        Engine = WitEngineSdk.Instance;
        // The host's log is the rig's: the activities' own numbers are read from it.
        Engine.Reload(useIsolatedContext: false, logger: Log, moduleFolder: host, configureServices: services =>
        {
            services.AddSingleton<IWitBlobService>(Blobs);
            services.AddSingleton<IWitNodesManager>(Nodes);
            services.AddSingleton<ILogger>(Log);
            services.AddActivityAdapter<WitActivityRigValidateBlend, WitActivityAdapterRigValidateBlend>();
        });

        WitEngineNodeSdk.Instance.Reload(useIsolatedContext: false, moduleFolder: node, configureServices: services => services.AddSingleton<IWitBlobService>(Blobs));
        Assert.That(VisionRenderNodeModule.Initialized, Is.True, "the nodes loaded the rig's Render from this very assembly");
    }

    [OneTimeTearDown]
    public void RunTearDown()
    {
        VisionRigScenario.Current = VisionRigScenario.Honest(0, 0, 0);
        VisionRigModules.TryDelete(m_storagePath);
    }

    #endregion

    #region Tools

    /// <summary>A bundled script, by name.</summary>
    /// <param name="name">The script's name, without its ending.</param>
    /// <returns>Its text.</returns>
    protected static string Script(string name)
    {
        return VisionTestPaths.ReadText($"{SCRIPTS}/{name}.wit");
    }

    /// <summary>
    /// A script with Render's own return collection in place of Vision's: Grid tells Render which chunk each answer was
    /// returned for, and Vision hears nothing, as on a Grid older than 1.4.0.
    /// </summary>
    /// <param name="name">The script's name, without its ending.</param>
    /// <returns>Its text.</returns>
    protected static string Unbound(string name)
    {
        return Script(name).Replace("VisionAnswerCollection:", "RenderAnnotatedBatchCollection:", StringComparison.Ordinal);
    }

    /// <summary>The options of a run.</summary>
    /// <param name="first">The first frame.</param>
    /// <param name="last">The last frame.</param>
    /// <param name="rate">The sampling rate.</param>
    /// <param name="batchSize">The chunk size.</param>
    /// <returns>The options.</returns>
    protected static VisionOptionsData Options(int first, int last, double rate = VisionOptionsRules.DEFAULT_SAMPLING_RATE, int batchSize = 32)
    {
        return new VisionOptionsData
        {
            FirstFrame = first,
            LastFrame = last,
            ResolutionX = VisionRigFrames.SIDE,
            ResolutionY = VisionRigFrames.SIDE,
            Samples = 16,
            SamplingRate = rate,
            BatchSize = batchSize
        };
    }

    /// <summary>Runs a script of the Vision run's signature on the rig to its end, and reads and holds what it left.</summary>
    /// <param name="script">The script's text.</param>
    /// <param name="scenario">What the nodes do.</param>
    /// <param name="options">The run's options.</param>
    /// <returns>The run.</returns>
    private protected async Task<VisionRigRun> RunAsync(string script, VisionRigScenario scenario, VisionOptionsData options)
    {
        var (job, status) = await ProcessAsync(script, scenario, options, VisionRigFrames.Manifest(), new RenderSceneRefData());
        VisionJobSnapshot.AssertKept(job.Variables);
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), $"{status}; {string.Join(" | ", Log.Problems())}");

        var run = VisionRigRun.Read(job, Blobs, scenario, Log.Reads());
        TestContext.Out.WriteLine($"rig {TestContext.CurrentContext.Test.MethodName}: {run.Describe()}");
        AssertReads(run);
        AssertDocuments(run);
        WriteForPython(run);
        return run;
    }

    /// <summary>
    /// Runs the bundled <c>VisionDataset</c> on a template, options or a scene it refuses, and holds that it failed
    /// before a machine was asked for a frame.
    /// </summary>
    /// <param name="inventory">The template's inventory, as <c>Render.ValidateBlend</c> writes it.</param>
    /// <param name="options">The run's options.</param>
    /// <param name="manifest">The run's manifest; null for the rig's own.</param>
    /// <param name="scene">The scene the run is given; null for a packed one.</param>
    /// <returns>Why the run failed, as the job says it.</returns>
    protected async Task<string> RefusedAsync(string inventory, VisionOptionsData options, VisionManifestData? manifest = null, RenderSceneRefData? scene = null)
    {
        var scenario = new VisionRigScenario { Nodes = VisionRigScenario.Honest(0, 0, 0).Nodes, Inventory = inventory };
        var (job, status) = await ProcessAsync(Script("VisionDataset"), scenario, options, manifest ?? VisionRigFrames.Manifest(), scene ?? new RenderSceneRefData());

        VisionJobSnapshot.AssertKept(job.Variables);
        Assert.Multiple(() =>
        {
            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Failed), status.ToString());
            Assert.That(scenario.Answers, Is.Empty, "nothing was rendered");
            Assert.That(job.Variables["inventory"].Value, Is.EqualTo(inventory), "the submitter reads what Render said of the template");
        });
        return $"{status}; {string.Join(" | ", Log.Problems())}";
    }

    private async Task<(IWitJob Job, IWitProcessingStatus Status)> ProcessAsync(string script, VisionRigScenario scenario, VisionOptionsData options,
        VisionManifestData manifest, RenderSceneRefData scene)
    {
        VisionRigScenario.Current = scenario;
        Log.Clear();
        var manifestBlob = await Blobs.UploadBytesAsync(VisionManifestWriter.Write(manifest), "manifest.json");
        scene.BlendBlobId = await Blobs.UploadBytesAsync(Encoding.UTF8.GetBytes(TEMPLATE), "template.blend");

        var job = Engine.Compile(script.Replace(VALIDATE, RIG_VALIDATE, StringComparison.Ordinal));
        return (job, await Engine.ScheduleAndWaitAsync(job, scene, manifestBlob, options));
    }

    /// <summary>The honest label digest of every frame of a range on the first platform.</summary>
    /// <param name="first">The first frame.</param>
    /// <param name="last">The last frame.</param>
    /// <returns>The digests by frame.</returns>
    protected static Dictionary<int, string> HonestDigests(int first, int last)
    {
        return VisionRigFrames.Rows(Enumerable.Range(first, last - first + 1), 0).ToDictionary(row => row.Frame, row => row.LabelDigest);
    }

    /// <summary>
    /// Holds every document of a run to its closed schema, the dataset to its shards (each COCO file the SHA-256
    /// <c>dataset.json</c> names, each archive the settled one), and every document to naming nothing of a machine: no
    /// node, no folder, no user, no machine name.
    /// </summary>
    private void AssertDocuments(VisionRigRun run)
    {
        var forbidden = new List<string> { m_storagePath, Blobs.Folder, "@Rig" };
        forbidden.AddRange(Nodes.CompatibleNodes.SelectMany(node => new[] { node.NodeId.ToString("N"), node.NodeId.ToString("D") }));
        if (Environment.MachineName.Length >= 3)
            forbidden.Add(Environment.MachineName);
        if (Environment.UserName.Length >= 3)
            forbidden.Add(Environment.UserName);

        Assert.Multiple(() =>
        {
            foreach (var (file, bytes) in run.Documents())
            {
                var text = Encoding.UTF8.GetString(bytes);
                foreach (var line in file == VisionDocumentWords.SAMPLES_FILE ? text.Split('\n', StringSplitOptions.RemoveEmptyEntries) : [text])
                {
                    using var document = JsonDocument.Parse(line);
                    Assert.That(VisionSchemaCheck.IsValid(VisionSchemaTests.Schema(SchemaOf(file)), document.RootElement), Is.True, $"{file} by its schema");
                }

                foreach (var word in forbidden)
                    Assert.That(text, Does.Not.Contain(word).IgnoreCase, $"{file} names something of a machine");
            }

            using var dataset = JsonDocument.Parse(run.Dataset);
            using var report = JsonDocument.Parse(run.Report);
            using var integrity = JsonDocument.Parse(run.Integrity);
            using var provenance = JsonDocument.Parse(run.Provenance);
            var violations = VisionDocumentsValidator.Check(dataset.RootElement, run.SampleLines(), report.RootElement, integrity.RootElement, provenance.RootElement);
            Assert.That(violations.Select(violation => $"{violation.Rule}: {violation.Detail}"), Is.Empty, "the documents hold together (the Model's validator)");

            var shards = dataset.RootElement.GetProperty("shards").EnumerateArray().ToList();
            Assert.That(shards, Has.Count.EqualTo(run.Shards.Count), "a shard is an archive and a COCO file");
            for (var i = 0; i < shards.Count && i < run.Shards.Count; i++)
            {
                Assert.That(shards[i].GetProperty("annotations_sha256").GetString(), Is.EqualTo(Sha256(run.Shards[i].Coco)));
                Assert.That(shards[i].GetProperty("images_sha256").GetString(), Is.EqualTo(Sha256(run.Shards[i].Archive)));
                Assert.That(shards[i].GetProperty("images_bytes").GetInt64(), Is.EqualTo(run.Shards[i].Archive.LongLength));
            }
        });
    }

    /// <summary>
    /// Holds what the activities that read the fan-outs read of the answers' blobs, as they logged it: each of them read
    /// every archive it read once, its SHA-256 and its checker from the same bytes.
    /// </summary>
    private static void AssertReads(VisionRigRun run)
    {
        Assert.Multiple(() =>
        {
            Assert.That(run.Reads.Select(read => read.Activity), Is.AnyOf(new[] { "Vision.Repairs", "Vision.Disputes", "Vision.Settle" },
                    new[] { "Vision.Repairs", "Vision.Rechecks", "Vision.Disputes", "Vision.Settle" }),
                "every activity that reads the fan-outs logged what it read");
            Assert.That(run.Reads.Where(read => read.Activity == "Vision.Settle").Sum(read => read.Archives), Is.GreaterThan(0), "Vision.Settle read the archives");
            foreach (var read in run.Reads)
                Assert.That(read.ArchiveBytesRead, Is.EqualTo(read.ArchiveBytes), $"{read.Activity} reads every archive once");
        });
    }

    /// <summary>Writes every shard's COCO file with the rows it was written from, and its archive, for the build server's Python step.</summary>
    private void WriteForPython(VisionRigRun run)
    {
        var coco = VisionTestPaths.PythonOut("coco");
        var archives = VisionTestPaths.PythonOut("archives");
        if (coco == null || archives == null)
            return;

        var stem = $"rig-{GetType().Name}-{TestContext.CurrentContext.Test.MethodName}-{Guid.NewGuid():N}";
        var settled = VisionDocuments.Shards(run.Ledger);
        for (var i = 0; i < settled.Count; i++)
        {
            var name = $"{stem}-{VisionDocumentWords.ShardName(settled[i].Index)}";
            var rows = Blobs.Read(settled[i].AnnotationsBlobId);
            File.WriteAllBytes(Path.Combine(coco, name + ".json"), run.Shards[i].Coco);
            File.WriteAllBytes(Path.Combine(coco, name + ".rows.jsonl"), rows);

            var images = VisionAnnotationsReader.ReadBlob(rows).Rows.Where(row => row.Status == RenderAnnotationStatus.OK).ToList();
            File.WriteAllBytes(Path.Combine(archives, name + ".zip"), run.Shards[i].Archive);
            File.WriteAllText(Path.Combine(archives, name + ".zip.json"),
                $"{{\"width\":{VisionRigFrames.SIDE},\"height\":{VisionRigFrames.SIDE},\"frames\":[{string.Join(',', images.Select(row => row.Frame))}],"
                + $"\"sha256\":[{string.Join(',', images.Select(row => $"\"{row.ImageSha256}\""))}],\"word\":null}}");
        }
    }

    private static string SchemaOf(string file)
    {
        return file switch
        {
            VisionDocumentWords.DATASET_FILE => "vision-dataset.schema.json",
            VisionDocumentWords.SAMPLES_FILE => "vision-samples.schema.json",
            VisionDocumentWords.REPORT_FILE => "vision-report.schema.json",
            VisionDocumentWords.INTEGRITY_FILE => "vision-integrity.schema.json",
            VisionDocumentWords.PROVENANCE_FILE => "vision-provenance.schema.json",
            _ => "vision-coco.schema.json"
        };
    }

    private static string Sha256(byte[] bytes)
    {
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
    }

    #endregion

    #region Properties

    /// <summary>The engine host.</summary>
    protected IWitEngine Engine { get; private set; } = null!;

    /// <summary>The blob store of the host and the nodes.</summary>
    private protected VisionTestBlobService Blobs { get; private set; } = null!;

    /// <summary>The rig's nodes.</summary>
    private protected VisionRigNodes Nodes { get; private set; } = null!;

    /// <summary>The host's log, cleared when a run starts: the activities' own numbers are read from it.</summary>
    private protected VisionRigLog Log { get; } = new();

    #endregion
}
