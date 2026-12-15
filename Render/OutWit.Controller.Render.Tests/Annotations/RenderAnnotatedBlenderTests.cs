using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Mock;
using OutWit.Controller.Render.Tests.Utils;
using OutWit.Controller.Render.Utils;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// The render side of the annotated batch check: <c>Render.FrameBatch.Annotated</c> run through the engine's
/// host and a node, with the Blender the controller pins, on the rig of <c>make_annotated_rig.py</c> (built
/// once by the workflow and rendered on every operating system) and on the standing rig of the object index
/// check. It leaves every result, blob and line the activity logged for <c>check_annotated.py</c> (one
/// runner) and <c>compare_annotated.py</c> (the operating systems against each other), and the PNGs of the
/// archives for <c>Metadata/check_render_metadata.py</c>.
///
/// Cases, at 256x256 and 4 samples:
/// <list type="bullet">
/// <item><c>rig</c>: frames 1..32, one chunk, the denoiser off;</item>
/// <item><c>rig-again</c>: the same chunk once more (the digests and the archive's bytes must be the same);</item>
/// <item><c>rig-grid</c>: frames 33..64 split into two chunks by <c>Render.SplitBatched</c> and sent by
/// <c>Grid.ForEach</c> (each result must be bound to its chunk);</item>
/// <item><c>rig-denoise</c>: frames 1..4 with the denoiser on (the labels must be those of <c>rig</c>);</item>
/// <item><c>standing</c>: the standing rig, which renders two view layers: the fault <c>index_missing</c>;</item>
/// <item><c>benchmark-chunk</c>: frames 1..32 at the size and samples of the activity's benchmark, after the
/// benchmark itself: what the node's rate says against what a chunk of another scene took, for
/// <c>compare_annotated.py</c> to set the operating systems side by side.</item>
/// </list>
/// The device is the controller's own choice. A hosted runner has no GPU Cycles can use, so every chunk here ends
/// on the CPU: what a GPU writes is not held by this check.
/// </summary>
/// <remarks>
/// It runs only where the render-blender workflow asks for it: <c>OUTWIT_RENDER_ANNOTATED_OUT</c> names the
/// folder for the files and <c>OUTWIT_RENDER_ANNOTATED_RIG</c> the rig; without them every case is ignored.
/// </remarks>
[TestFixture]
[NonParallelizable]
public sealed class RenderAnnotatedBlenderTests
{
    #region Constants

    private const string OUT_VARIABLE = "OUTWIT_RENDER_ANNOTATED_OUT";

    private const string RIG_VARIABLE = "OUTWIT_RENDER_ANNOTATED_RIG";

    private const string STANDING_RIG_SUBPATH = "Render/OutWit.Controller.Render.Tests/ObjectIndex/make_index_rig.py";

    private const int SIZE = 256;

    private const int SAMPLES = 4;

    private static readonly TimeSpan BLENDER_TIMEOUT = TimeSpan.FromMinutes(10);

    private static readonly JsonSerializerOptions JSON_OPTIONS = new() { WriteIndented = true };

    private const string DIRECT_SCRIPT = """
                                         Job:Annotated(RenderTaskBatch:task)
                                         {
                                             RenderAnnotatedBatch:result = Render.FrameBatch.Annotated(task);
                                         }
                                         """;

    private const string GRID_SCRIPT = """
                                       Job:AnnotatedGrid(Blob:scene, Int:first, Int:last, RenderOptions:opts)
                                       {
                                           RenderTaskBatchCollection:tasks = Render.SplitBatched(scene, first, last, opts);
                                           RenderAnnotatedBatchCollection:rendered = Grid.ForEach(task in tasks) => Render.FrameBatch.Annotated(task);
                                       }
                                       """;

    #endregion

    #region Fields

    private readonly List<Dictionary<string, object?>> m_cases = [];

    private Dictionary<string, object?>? m_benchmark;

    private string? m_outDir;

    private string m_rootDir = string.Empty;

    private string m_rigPath = string.Empty;

    private string m_standingPath = string.Empty;

    private string m_blenderVersion = string.Empty;

    private RenderTestBlobService m_blobService = null!;

    private RenderCapturingLogger m_nodeLogger = null!;

    private IWitEngine m_engine = null!;

    #endregion

    #region Setup

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        var outDir = Environment.GetEnvironmentVariable(OUT_VARIABLE);
        var rig = Environment.GetEnvironmentVariable(RIG_VARIABLE);
        if (string.IsNullOrWhiteSpace(outDir) || string.IsNullOrWhiteSpace(rig))
            Assert.Ignore($"{OUT_VARIABLE} and {RIG_VARIABLE} are not set: only the render-blender workflow renders these cases.");

        var solutionRoot = RenderTestAssetPaths.FindSolutionRoot();
        Assert.That(solutionRoot, Is.Not.Null, "The solution root was not found.");
        var blenderDir = RenderTestAssetPaths.ResolveBlenderDir(solutionRoot!);
        Assert.That(blenderDir, Is.Not.Null, "This platform has no packaged Blender.");
        var runner = new BlenderRunner(blenderDir!, NullLogger.Instance);
        Assert.That(runner.IsAvailable, Is.True, $"No Blender under {blenderDir}.");
        m_blenderVersion = await runner.GetVersionAsync();

        m_outDir = Path.GetFullPath(outDir!);
        Directory.CreateDirectory(m_outDir);

        // The scenes lie in a work folder under the user's home, as a node's copy does: a path of it in any
        // output would carry the user's name too.
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        m_rootDir = Path.Combine(home, $"outwit-render-annotated-{Guid.NewGuid():N}");
        Directory.CreateDirectory(m_rootDir);
        m_rigPath = Path.Combine(m_rootDir, "rig.blend");
        File.Copy(rig!, m_rigPath);
        m_standingPath = Path.Combine(m_rootDir, "standing.blend");
        await BuildStandingRigAsync(runner, Path.Combine(solutionRoot!, STANDING_RIG_SUBPATH.Replace('/', Path.DirectorySeparatorChar)));

        var controllersPath = RenderTestAssetPaths.FindControllersPath();
        Assert.That(controllersPath, Is.Not.Null, "@Controllers was not found.");

        m_blobService = new RenderTestBlobService(Path.Combine(m_rootDir, "blobs"));
        m_nodeLogger = new RenderCapturingLogger();
        WitEngineNodeSdk.Instance.Reload(
            useIsolatedContext: false,
            logger: m_nodeLogger,
            moduleFolder: controllersPath,
            configureServices: services => services.AddSingleton<IWitBlobService>(m_blobService));

        // The host runs a direct call of the activity itself, and sends Grid's tasks to the node: both
        // log to the capture, of which annotated-log.txt keeps the activity's own lines and those of its
        // device fallback ("Blender Render.FrameBatch.Annotated frames 1..32 failed on ...").
        m_engine = WitEngineSdk.Instance;
        m_engine.Reload(
            useIsolatedContext: false,
            logger: m_nodeLogger,
            moduleFolder: controllersPath,
            configureServices: services =>
            {
                services.AddSingleton<IWitBlobService>(m_blobService);
                services.AddSingleton<IWitNodesManager>(new RenderTestNodesManager(WitEngineNodeSdk.Instance));
            });

        WriteManifest();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        if (m_outDir == null)
            return;

        WriteManifest();
        try
        {
            Directory.Delete(m_rootDir, recursive: true);
        }
        catch
        {
            // Best effort: the runner is thrown away.
        }
    }

    #endregion

    #region Render Tests

    [Test]
    [Order(1)]
    public async Task TheRigChunkIsLabelledTest()
    {
        var result = await RunDirectAsync("rig", 1, 32, denoise: false);

        AssertLabelled(result, 32);
    }

    [Test]
    [Order(2)]
    public async Task TheSameChunkAgainGivesTheSameLabelsTest()
    {
        var result = await RunDirectAsync("rig-again", 1, 32, denoise: false);

        AssertLabelled(result, 32);
    }

    [Test]
    [Order(3)]
    public async Task ChunksSentByGridAreLabelledAndBoundTest()
    {
        var job = m_engine.Compile(GRID_SCRIPT);
        var sceneBlobId = m_blobService.RegisterExistingFile(m_rigPath);
        var options = Options(denoise: false);
        options.BatchSize = 16;

        var watch = Stopwatch.StartNew();
        var status = await WithTimeout(m_engine.ScheduleAndWaitAsync(job, sceneBlobId, 33, 64, options));
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);

        var rendered = ((IEnumerable<RenderAnnotatedBatchData?>)job.Variables["rendered"].Value!).OfType<RenderAnnotatedBatchData>()
            .OrderBy(result => result.FirstFrame).ToList();
        var bound = rendered.Count(result => RenderAnnotatedBatchBindings.ChunkOf(result) is { } chunk && chunk.Tasks.Min(task => task.Frame) == result.FirstFrame);
        Record("rig-grid", 33, 64, options, rendered, bound, watch.Elapsed);

        Assert.Multiple(() =>
        {
            Assert.That(rendered, Has.Count.EqualTo(2));
            foreach (var result in rendered)
                AssertLabelled(result, 16);
            Assert.That(bound, Is.EqualTo(2), "Grid told the collection which chunk each result answers");
        });
        RenderJobSnapshot.AssertKept(job.Variables);
    }

    [Test]
    [Order(4)]
    public async Task TheDenoiserDoesNotMoveTheLabelsTest()
    {
        var result = await RunDirectAsync("rig-denoise", 1, 4, denoise: true);

        AssertLabelled(result, 4);
    }

    [Test]
    [Order(5)]
    public async Task TwoRenderedViewLayersAreIndexMissingTest()
    {
        var result = await RunDirectAsync("standing", 1, 2, denoise: false, m_standingPath, size: 64);

        Assert.Multiple(() =>
        {
            Assert.That(result.Fault, Is.EqualTo(RenderAnnotatedFault.INDEX_MISSING));
            Assert.That(result.ImagesBlobId, Is.EqualTo(Guid.Empty));
            Assert.That(result.Frames, Is.Zero);
        });
    }

    [Test]
    [Order(6)]
    public async Task TheBenchmarkRatesAChunkTest()
    {
        var measured = await WithTimeout(WitEngineNodeSdk.Instance.RunBenchmark(RenderAnnotator.LOG_PREFIX, (WitBenchmarkOptions)WitBenchmarkOptions.Default));
        m_benchmark = new Dictionary<string, object?>
        {
            ["rate"] = measured.Rate,
            ["unit"] = measured.Unit,
            ["dataset"] = measured.DatasetId,
            ["frames"] = measured.Iterations,
            ["seconds"] = measured.Elapsed.TotalSeconds
        };
        TestContext.Out.WriteLine($"benchmark: {measured.Rate:N0} {measured.Unit}, {measured.Iterations} frames in {measured.Elapsed.TotalSeconds:N1} s");

        var result = await RunDirectAsync("benchmark-chunk", 1, RenderAnnotatedBenchmark.FRAMES, RenderAnnotatedBenchmark.CreateOptions(), m_rigPath);

        AssertLabelled(result, RenderAnnotatedBenchmark.FRAMES);
        Assert.Multiple(() =>
        {
            Assert.That(measured.Rate, Is.GreaterThan(0));
            Assert.That(measured.Iterations, Is.GreaterThanOrEqualTo(RenderAnnotatedBenchmark.FRAMES));
            Assert.That(measured.DatasetId, Is.EqualTo(RenderAnnotatedBenchmark.DATASET_ID));
            Assert.That(measured.Unit, Is.EqualTo(RenderBenchmarkHelper.FRAME_UNIT));
        });
    }

    #endregion

    #region Tools

    private Task<RenderAnnotatedBatchData> RunDirectAsync(string name, int first, int last, bool denoise, string? scene = null, int size = SIZE)
    {
        return RunDirectAsync(name, first, last, Options(denoise, size), scene ?? m_rigPath);
    }

    private async Task<RenderAnnotatedBatchData> RunDirectAsync(string name, int first, int last, RenderOptionsData options, string scene)
    {
        var job = m_engine.Compile(DIRECT_SCRIPT);
        var batch = new RenderTaskBatchData
        {
            SceneBlobId = m_blobService.RegisterExistingFile(scene),
            Options = options,
            Tasks = Enumerable.Range(first, last - first + 1).Select(frame => new RenderTaskData { Frame = frame, TaskIndex = frame - 1, Options = options }).ToList()
        };

        var watch = Stopwatch.StartNew();
        var status = await WithTimeout(m_engine.ScheduleAndWaitAsync(job, batch));
        watch.Stop();
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);

        var result = (RenderAnnotatedBatchData)job.Variables["result"].Value!;
        Record(name, first, last, options, [result], null, watch.Elapsed);
        RenderJobSnapshot.AssertKept(job.Variables);
        return result;
    }

    private static RenderOptionsData Options(bool denoise, int size = SIZE)
    {
        return new RenderOptionsData { Samples = SAMPLES, ResolutionX = size, ResolutionY = size, Denoise = denoise };
    }

    private void AssertLabelled(RenderAnnotatedBatchData result, int frames)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.Fault, Is.Empty);
            Assert.That(result.Frames, Is.EqualTo(frames));
            Assert.That(result.LabelDigest, Has.Length.EqualTo(64));
            Assert.That(result.ImagesSha256, Has.Length.EqualTo(64));
            Assert.That(result.AnnotationsSha256, Has.Length.EqualTo(64));
            Assert.That(result.BlenderVersion, Does.StartWith("Blender 5."));
            Assert.That(result.ReaderVersion, Is.EqualTo("TinyEXR.NET 1.3.0"));
        });
    }

    /// <summary>
    /// Copies a case's results and blobs to the output folder, its archives' PNGs for the metadata checker, and
    /// the lines the activity logged so far.
    /// </summary>
    private void Record(
        string name, int first, int last, RenderOptionsData options, IReadOnlyList<RenderAnnotatedBatchData> results, int? bound, TimeSpan elapsed)
    {
        var files = new List<Dictionary<string, object?>>();
        var pngs = new List<string>();
        for (var i = 0; i < results.Count; i++)
        {
            var result = results[i];
            var stem = results.Count == 1 ? name : $"{name}-{i + 1}";
            File.WriteAllText(Path.Combine(m_outDir!, $"{stem}.result.json"), JsonSerializer.Serialize(result, JSON_OPTIONS));
            var entry = new Dictionary<string, object?> { ["result"] = $"{stem}.result.json" };
            if (result.ImagesBlobId != Guid.Empty)
            {
                File.Copy(m_blobService.GetStoredPath(result.ImagesBlobId), Path.Combine(m_outDir!, $"{stem}.images.zip"), overwrite: true);
                File.Copy(m_blobService.GetStoredPath(result.AnnotationsBlobId), Path.Combine(m_outDir!, $"{stem}.annotations.jsonl"), overwrite: true);
                entry["images"] = $"{stem}.images.zip";
                entry["annotations"] = $"{stem}.annotations.jsonl";

                var pngDir = Path.Combine(m_outDir!, "pngs", stem);
                Directory.CreateDirectory(pngDir);
                using var zip = ZipFile.OpenRead(Path.Combine(m_outDir!, $"{stem}.images.zip"));
                foreach (var image in zip.Entries)
                {
                    image.ExtractToFile(Path.Combine(pngDir, image.Name), overwrite: true);
                    pngs.Add($"{stem}/{image.Name}");
                }
            }

            files.Add(entry);
        }

        m_cases.Add(new Dictionary<string, object?>
        {
            ["name"] = name,
            ["frames"] = new[] { first, last },
            ["denoise"] = options.Denoise,
            ["pixel_samples"] = (long)options.ResolutionX * options.ResolutionY * options.Samples * (last - first + 1),
            ["seconds"] = elapsed.TotalSeconds,
            ["results"] = files,
            ["bound"] = bound,
            ["pngs"] = pngs
        });
        WriteManifest();
    }

    private void WriteManifest()
    {
        if (m_outDir == null)
            return;

        var lines = m_nodeLogger?.Lines ?? [];
        File.WriteAllLines(Path.Combine(m_outDir, "annotated-log.txt"), lines.Where(line =>
            line.StartsWith(RenderAnnotator.LOG_PREFIX, StringComparison.Ordinal)
            || line.StartsWith($"Blender {RenderAnnotator.LOG_PREFIX}", StringComparison.Ordinal)));

        var common = new Dictionary<string, object?>
        {
            ["blender"] = m_blenderVersion,
            ["rootDir"] = m_rootDir,
            ["workDir"] = m_rootDir,
            ["homeDir"] = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ["tempDir"] = Path.GetTempPath(),
            ["blendFiles"] = new[] { m_rigPath, m_standingPath }
        };

        var manifest = new Dictionary<string, object?>(common)
        {
            ["log"] = "annotated-log.txt",
            ["benchmark"] = m_benchmark,
            ["cases"] = m_cases
        };
        File.WriteAllText(Path.Combine(m_outDir, "annotated.json"), JsonSerializer.Serialize(manifest, JSON_OPTIONS));

        // The PNGs as the render-metadata checker reads cases: one case of PNG files per chunk.
        var pngCases = m_cases
            .Where(item => ((List<string>)item["pngs"]!).Count > 0)
            .Select(item => new Dictionary<string, object?>
            {
                ["name"] = item["name"],
                ["engine"] = RenderEngine.Cycles.ToString(),
                ["format"] = RenderFormat.PNG.ToString(),
                ["shape"] = "single",
                ["scene"] = "rig",
                ["pair"] = null,
                ["files"] = item["pngs"]
            })
            .ToList();
        var pngManifest = new Dictionary<string, object?>(common)
        {
            ["engines"] = new[] { RenderEngine.Cycles.ToString() },
            ["planned"] = pngCases.Select(item => item["name"]).ToArray(),
            ["cases"] = pngCases
        };
        Directory.CreateDirectory(Path.Combine(m_outDir, "pngs"));
        File.WriteAllText(Path.Combine(m_outDir, "pngs", "manifest.json"), JsonSerializer.Serialize(pngManifest, JSON_OPTIONS));
    }

    private async Task BuildStandingRigAsync(BlenderRunner runner, string script)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = runner.BlenderExecutablePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in new[]
                 {
                     "-b", "--factory-startup", "--python-exit-code", "1", "--python", script, "--",
                     m_standingPath, Path.Combine(m_rootDir, "elsewhere", "missing_absolute.png")
                 })
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo)!;
        using var timeout = new CancellationTokenSource(BLENDER_TIMEOUT);
        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        Assert.That(process.ExitCode, Is.EqualTo(0), $"The standing rig was not built:\n{await stdout}{await stderr}");
    }

    private static async Task<T> WithTimeout<T>(Task<T> run)
    {
        var finished = await Task.WhenAny(run, Task.Delay(BLENDER_TIMEOUT));
        Assert.That(finished, Is.SameAs(run), $"no result within {BLENDER_TIMEOUT.TotalMinutes:0} minutes");
        return await run;
    }

    #endregion
}
