using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Tests.Mock;
using OutWit.Controller.Render.Utils;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Tests.Benchmark;

/// <summary>
/// The benchmark of <c>Render.FrameBatch.Annotated</c> with a played Blender (<see cref="RenderTestBlender"/>):
/// one scene, a one-frame chunk that is not timed, then whole chunks on the device the activity takes, the rate in
/// the pixel-samples of the activity's work estimate; a fault is no rate; and nothing is left behind.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class RenderAnnotatedBenchmarkTests
{
    #region Fields

    private string m_root = null!;

    #endregion

    #region Setup

    [SetUp]
    public void Setup()
    {
        m_root = Path.Combine(Path.GetTempPath(), $"outwit-annotated-benchmark-{Guid.NewGuid():N}");
        Directory.CreateDirectory(m_root);
        BlenderDeviceLadder.ForgetBackends();
    }

    [TearDown]
    public void TearDown()
    {
        BlenderDeviceLadder.ForgetBackends();
        if (Directory.Exists(m_root))
            Directory.Delete(m_root, recursive: true);
    }

    #endregion

    #region Tests

    [Test]
    public async Task TheTimedWorkIsAWholeChunkTest()
    {
        var blender = Node((RenderDevice.OPTIX, RenderTestBlenderOutcome.Renders));

        var result = await MeasureAsync(blender, TimeSpan.Zero);

        Assert.Multiple(() =>
        {
            Assert.That(blender.Scenes, Is.EqualTo(1), "one scene for every chunk");
            Assert.That(blender.Chunks, Is.EqualTo(new[] { 1, RenderAnnotatedBenchmark.FRAMES }), "a frame to warm up, then the chunk");
            Assert.That(result.Iterations, Is.EqualTo(RenderAnnotatedBenchmark.FRAMES));
            Assert.That(result.Elapsed, Is.GreaterThan(TimeSpan.Zero));
            Assert.That(result.Rate, Is.EqualTo(RenderAnnotatedBenchmark.ComputeRate(RenderAnnotatedBenchmark.FRAMES, result.Elapsed)).Within(1e-6));
            Assert.That(result.Unit, Is.EqualTo(RenderBenchmarkHelper.FRAME_UNIT), "the unit of the work estimate");
            Assert.That(result.DatasetId, Is.EqualTo("benchmark-annotated-chunk@v1"));
            Assert.That(Directory.GetFileSystemEntries(m_root), Is.Empty, "nothing is left in the node's temp folder");
        });
    }

    [Test]
    public async Task ShortChunksAreRepeatedUpToALimitTest()
    {
        var blender = Node();

        var result = await MeasureAsync(blender, TimeSpan.FromHours(1));

        Assert.Multiple(() =>
        {
            Assert.That(blender.Chunks, Has.Count.EqualTo(5), "the warm-up and four chunks");
            Assert.That(result.Iterations, Is.EqualTo(4 * RenderAnnotatedBenchmark.FRAMES));
        });
    }

    [Test]
    public async Task TheRateIsThatOfTheDeviceTheActivityEndsOnTest()
    {
        var gpu = await MeasureAsync(Node((RenderDevice.CUDA, RenderTestBlenderOutcome.Renders)), TimeSpan.Zero);
        BlenderDeviceLadder.ForgetBackends();
        var failing = Node((RenderDevice.CUDA, RenderTestBlenderOutcome.OutOfMemory));
        var fallback = await MeasureAsync(failing, TimeSpan.Zero);

        Assert.Multiple(() =>
        {
            Assert.That(gpu.Custom![RenderBenchmarkHelper.CUSTOM_RENDER_DEVICE], Is.EqualTo("GPU"));
            Assert.That(gpu.Custom[RenderBenchmarkHelper.CUSTOM_RENDER_BACKEND], Is.EqualTo("CUDA"));
            Assert.That(fallback.Custom![RenderBenchmarkHelper.CUSTOM_RENDER_DEVICE], Is.EqualTo("CPU"));
            Assert.That(failing.Attempts, Is.EqualTo(new[] { RenderTestBlender.PROBE, "CPU", RenderTestBlender.PROBE, "CPU" }),
                "a chunk of such a node pays for the attempt that fails, and so does its rate");
        });
    }

    [Test]
    public void AFaultIsNoRateTest()
    {
        var blender = Node((RenderDevice.CPU, RenderTestBlenderOutcome.Crashes));

        var exception = Assert.ThrowsAsync<InvalidOperationException>(() => MeasureAsync(blender, TimeSpan.Zero));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.Message, Does.Contain("blender_failed"));
            Assert.That(Directory.GetFileSystemEntries(m_root), Is.Empty);
        });
    }

    #endregion

    #region Tools

    private static RenderTestBlender Node(params (RenderDevice Device, RenderTestBlenderOutcome Outcome)[] devices)
    {
        return new RenderTestBlender(devices.ToDictionary(item => item.Device, item => item.Outcome));
    }

    private Task<WitBenchmarkResult> MeasureAsync(RenderTestBlender blender, TimeSpan minDuration)
    {
        var options = new WitBenchmarkOptions { MinDuration = minDuration };
        return RenderAnnotatedBenchmark.MeasureAsync(
            blender.RunAsync, new WitTempStorageDefault(m_root), options, new RenderCapturingLogger(), CancellationToken.None);
    }

    #endregion
}
