using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// The node benchmark of <c>Render.FrameBatch.Annotated</c>: a whole chunk, run by the activity's own code on
/// a scene built in code, timed from the start of Blender to the last byte of the two blobs.
///
/// The Cycles frame benchmark times the render loop alone, at 512x512 and 128 samples. An annotated chunk is made
/// of small frames of few samples, and a part of its time is not the render: Blender's start, the scene's sync,
/// writing the EXR and the PNG, and then the labels, on the CPU. The faster the GPU, the larger that part. Rated
/// by the render alone, a GPU node would be given many more frames than it can label in the time, and every
/// fan-out would wait for it.
///
/// So the timed work is what a node does for a dataset's default chunk: <see cref="FRAMES"/> frames of
/// <see cref="WIDTH"/>x<see cref="HEIGHT"/> at <see cref="SAMPLES"/> samples, on the device the activity takes
/// (the same probe, memo and fallback: <see cref="RenderAnnotatedRender"/>), then
/// <see cref="RenderAnnotator.Collect(IReadOnlyList{int}, RenderAnnotatedFrames, string, string, CancellationToken)"/>:
/// the EXRs read and checked, the boxes, counts and masks, the PNGs filtered, the archive and the rows written.
/// Not timed: building the scene, the one-frame chunk before it (a GPU compiles its kernels once, at its first
/// render), and what a node's network does (the scene's download, the blobs' upload). The rate is in the
/// pixel-samples a second of the activity's work estimate.
/// </summary>
internal static class RenderAnnotatedBenchmark
{
    #region Constants

    /// <summary>
    /// The workload of the rate: a rate of another workload must carry another id.
    /// </summary>
    public const string DATASET_ID = "benchmark-annotated-chunk@v1";

    /// <summary>
    /// The frames' width.
    /// </summary>
    public const int WIDTH = 320;

    /// <summary>
    /// The frames' height.
    /// </summary>
    public const int HEIGHT = 240;

    /// <summary>
    /// Cycles' samples a pixel.
    /// </summary>
    public const int SAMPLES = 32;

    /// <summary>
    /// The frames of the timed chunk: the default chunk of a Vision dataset.
    /// </summary>
    public const int FRAMES = 32;

    private const int GRID = 4;

    private const int MAX_BOUNCES = 4;

    private const int MAX_CHUNKS = 4;

    private const string SCENE_FILE = "scene.blend";

    private const string SCRIPT_FILE = "scene.py";

    #endregion

    #region Functions

    /// <summary>
    /// Runs the benchmark.
    /// </summary>
    /// <param name="blender">Runs Blender.</param>
    /// <param name="tempStorage">Where the scene and the chunks are written and deleted.</param>
    /// <param name="options">The engine's options; null for its defaults.</param>
    /// <param name="logger">The activity's logger.</param>
    /// <param name="cancellationToken">Cancels the benchmark.</param>
    /// <returns>The rate, and for the node itself the backend that rendered.</returns>
    /// <exception cref="InvalidOperationException">The scene was not built, or a chunk ended in a fault.</exception>
    /// <exception cref="OperationCanceledException">The benchmark was cancelled.</exception>
    public static async Task<WitBenchmarkResult> MeasureAsync(
        BlenderCall blender, IWitTempStorage tempStorage, IWitBenchmarkOptions? options, ILogger logger, CancellationToken cancellationToken)
    {
        var benchmarkOptions = options ?? WitBenchmarkOptions.Default;
        var workDir = Path.Combine(tempStorage.RootPath, $"outwit_benchmark_annotated_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(workDir);
            BlenderDeviceLadder.EndGpuRest();
            var scene = await BuildSceneAsync(blender, workDir, cancellationToken);

            for (var i = 0; i < Math.Max(1, benchmarkOptions.WarmupIterations); i++)
                await RunChunkAsync(blender, scene, 1, workDir, logger, cancellationToken);

            var chunks = 0;
            RenderDevice? backend;
            var stopwatch = Stopwatch.StartNew();
            do
            {
                backend = await RunChunkAsync(blender, scene, FRAMES, workDir, logger, cancellationToken);
                chunks++;
            }
            while (chunks < MAX_CHUNKS && stopwatch.Elapsed < benchmarkOptions.MinDuration);
            stopwatch.Stop();

            return new WitBenchmarkResult
            {
                Rate = ComputeRate(chunks * FRAMES, stopwatch.Elapsed),
                Unit = RenderBenchmarkHelper.FRAME_UNIT,
                Elapsed = stopwatch.Elapsed,
                Iterations = chunks * FRAMES,
                DatasetId = DATASET_ID,
                Custom = BuildCustom(backend, chunks * FRAMES, stopwatch.Elapsed)
            };
        }
        catch (RenderAnnotatedFaultException fault)
        {
            throw new InvalidOperationException($"The benchmark of {RenderAnnotator.LOG_PREFIX} ended with the fault {fault.Fault}.", fault);
        }
        finally
        {
            TryDelete(workDir);
        }
    }

    /// <summary>
    /// The pixel-samples a second of frames labelled in a time.
    /// </summary>
    /// <param name="frames">The frames.</param>
    /// <param name="elapsed">The time they took.</param>
    /// <returns>The rate; 0 for no time.</returns>
    public static double ComputeRate(int frames, TimeSpan elapsed)
    {
        return elapsed > TimeSpan.Zero
            ? (double)WIDTH * HEIGHT * SAMPLES * frames / elapsed.TotalSeconds
            : 0;
    }

    /// <summary>
    /// The options of the benchmark's chunks.
    /// </summary>
    /// <returns>The options.</returns>
    public static RenderOptionsData CreateOptions()
    {
        return new RenderOptionsData
        {
            Engine = RenderEngine.Cycles,
            ResolutionX = WIDTH,
            ResolutionY = HEIGHT,
            Samples = SAMPLES,
            Denoise = false
        };
    }

    #endregion

    #region Tools

    private static async Task<string> BuildSceneAsync(BlenderCall blender, string workDir, CancellationToken cancellationToken)
    {
        var scene = Path.Combine(workDir, SCENE_FILE);
        var script = Path.Combine(workDir, SCRIPT_FILE);
        await File.WriteAllLinesAsync(script, BlenderBenchmarkScript.BuildSceneFileScript(scene, GRID, MAX_BOUNCES), cancellationToken);

        var args = $"{BlenderRenderArgsBuilder.BuildBackgroundArgs()} --python-exit-code 1 --python \"{script}\"";
        var (exitCode, _, stderr) = await blender(args, cancellationToken);
        if (exitCode != 0 || !File.Exists(scene))
            throw new InvalidOperationException(
                $"The benchmark scene of {RenderAnnotator.LOG_PREFIX} was not built (exit {exitCode}). stderr tail: {BlenderInvocationParser.Tail(stderr, 500)}");

        return scene;
    }

    private static async Task<RenderDevice?> RunChunkAsync(
        BlenderCall blender, string scene, int count, string workDir, ILogger logger, CancellationToken cancellationToken)
    {
        var chunkDir = Path.Combine(workDir, $"chunk_{Guid.NewGuid():N}");
        Directory.CreateDirectory(chunkDir);

        var frames = Enumerable.Range(1, count).ToList();
        var rendered = await RenderAnnotatedRender.RenderAsync(blender, scene, CreateOptions(), frames, chunkDir, logger, cancellationToken);
        RenderAnnotator.Collect(
            frames, rendered, Path.Combine(chunkDir, RenderAnnotator.ARCHIVE_FILE), Path.Combine(chunkDir, RenderAnnotator.ANNOTATIONS_FILE),
            cancellationToken);

        return rendered.Backend;
    }

    private static IReadOnlyDictionary<string, string> BuildCustom(RenderDevice? backend, int frames, TimeSpan elapsed)
    {
        return new Dictionary<string, string>
        {
            [RenderBenchmarkHelper.CUSTOM_RENDER_DEVICE] = BlenderInvocationParser.IsGpuBackend(backend) ? "GPU" : "CPU",
            [RenderBenchmarkHelper.CUSTOM_RENDER_BACKEND] = backend?.ToString() ?? "unknown",
            [RenderBenchmarkHelper.CUSTOM_RENDER_RESOLUTION] = $"{WIDTH}x{HEIGHT}",
            [RenderBenchmarkHelper.CUSTOM_RENDER_SAMPLES] = SAMPLES.ToString(CultureInfo.InvariantCulture),
            [RenderBenchmarkHelper.CUSTOM_RENDER_FRAMES] = frames.ToString(CultureInfo.InvariantCulture),
            [RenderBenchmarkHelper.CUSTOM_RENDER_SECONDS] = elapsed.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture)
        };
    }

    private static void TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch
        {
            // Best effort: the node's temp sweep reclaims it later.
        }
    }

    #endregion
}
