using System.Text;
using System.Text.Json;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Mock;
using OutWit.Controller.Render.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// The device of <c>Render.FrameBatch.Annotated</c>, held on a whole chunk with a played Blender
/// (<see cref="RenderTestBlender"/>): the probe first, then what the node's memo says; a GPU that fails, in any
/// way, ends in a chunk rendered by the next backend or by the CPU, with the rows, the archive and the result a
/// node without a GPU gives, byte for byte; a scene no device can render is not tried twice; every structural
/// check runs whatever rendered the frame; and the device is in the node's log only.
///
/// What a real GPU writes is not held here, nor by any workflow: the hosted runners have none.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class RenderAnnotatedDeviceTests
{
    #region Constants

    private static readonly int[] FRAMES = [1, 2, 3];

    private static readonly string[] DEVICE_WORDS = ["OPTIX", "CUDA", "HIP", "METAL", "CPU", "GPU"];

    #endregion

    #region Fields

    private string m_root = null!;

    private RenderTestBlobService m_blobs = null!;

    private RenderCapturingLogger m_logger = null!;

    #endregion

    #region Setup

    [SetUp]
    public void Setup()
    {
        m_root = Path.Combine(Path.GetTempPath(), $"outwit-device-{Guid.NewGuid():N}");
        m_blobs = new RenderTestBlobService(Path.Combine(m_root, "blobs"));
        m_logger = new RenderCapturingLogger();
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

    #region Selection Tests

    [Test]
    public async Task ANodeWithAGpuRendersOnItTest()
    {
        var blender = Node((RenderDevice.OPTIX, RenderTestBlenderOutcome.Renders), (RenderDevice.CUDA, RenderTestBlenderOutcome.Renders));

        var result = await RunAsync(blender);

        Assert.Multiple(() =>
        {
            Assert.That(blender.Attempts, Is.EqualTo(new[] { RenderTestBlender.PROBE }), "one render, its device probed");
            Assert.That(result.Fault, Is.Empty);
            Assert.That(result.Frames, Is.EqualTo(FRAMES.Length));
            Assert.That(m_logger.Lines, Has.Some.EqualTo("Render.FrameBatch.Annotated: frames 1..3 rendered on OPTIX"));
        });
    }

    [Test]
    public async Task ANodeWithoutAGpuRendersOnTheCpuTest()
    {
        var blender = Node();

        var result = await RunAsync(blender);

        Assert.Multiple(() =>
        {
            Assert.That(blender.Attempts, Is.EqualTo(new[] { RenderTestBlender.PROBE }));
            Assert.That(result.Fault, Is.Empty);
            Assert.That(m_logger.Lines, Has.Some.EqualTo("Render.FrameBatch.Annotated: frames 1..3 rendered on CPU"));
        });
    }

    [Test]
    public async Task TheNextChunkStartsOnTheBackendThatRenderedTest()
    {
        var blender = Node((RenderDevice.OPTIX, RenderTestBlenderOutcome.Crashes), (RenderDevice.CUDA, RenderTestBlenderOutcome.Renders));

        await RunAsync(blender);
        await RunAsync(blender);

        Assert.That(blender.Attempts, Is.EqualTo(new[] { RenderTestBlender.PROBE, "CUDA", "CUDA" }), "the node's memo, as for every Cycles batch");
    }

    #endregion

    #region Fallback Tests

    [TestCase(RenderTestBlenderOutcome.Crashes, new[] { RenderTestBlender.PROBE, "CUDA", "CPU" })]
    [TestCase(RenderTestBlenderOutcome.LosesAFrame, new[] { RenderTestBlender.PROBE, "CUDA", "CPU" })]
    [TestCase(RenderTestBlenderOutcome.RefusesDevice, new[] { RenderTestBlender.PROBE, "CUDA", "CPU" })]
    [TestCase(RenderTestBlenderOutcome.ReportsADeviceError, new[] { RenderTestBlender.PROBE, "CUDA", "CPU" })]
    [TestCase(RenderTestBlenderOutcome.Stalls, new[] { RenderTestBlender.PROBE, "CPU" })]
    [TestCase(RenderTestBlenderOutcome.OutOfMemory, new[] { RenderTestBlender.PROBE, "CPU" })]
    [TestCase(RenderTestBlenderOutcome.Aborts, new[] { RenderTestBlender.PROBE, "CPU" })]
    public async Task AGpuThatFailsEndsInTheCpuWithTheSameAnswerTest(object outcome, string[] attempts)
    {
        var failure = (RenderTestBlenderOutcome)outcome;
        var cpuNode = await RunAsync(Node());
        BlenderDeviceLadder.ForgetBackends();
        var blender = Node((RenderDevice.OPTIX, failure), (RenderDevice.CUDA, failure));

        var result = await RunAsync(blender);

        Assert.Multiple(() =>
        {
            Assert.That(blender.Attempts, Is.EqualTo(attempts));
            Assert.That(result.Fault, Is.Empty, "a GPU's failure is no lost answer");
            Assert.That(Statuses(result), Is.EqualTo(new[] { "ok", "ok", "ok" }), "no file of a failed attempt is read");
        });
        AssertSameAnswer(result, cpuNode);
        AssertNothingLeft();
    }

    [TestCase(RenderTestBlenderOutcome.Crashes)]
    [TestCase(RenderTestBlenderOutcome.Aborts)]
    [TestCase(RenderTestBlenderOutcome.ReportsADeviceError)]
    public async Task AGpuThatFailsChunkAfterChunkIsLeftAloneTest(object outcome)
    {
        var blender = Node((RenderDevice.OPTIX, (RenderTestBlenderOutcome)outcome));

        for (var chunk = 0; chunk < 5; chunk++)
            Assert.That((await RunAsync(blender)).Fault, Is.Empty);

        Assert.That(blender.Attempts, Is.EqualTo(new[]
        {
            RenderTestBlender.PROBE, "CPU", RenderTestBlender.PROBE, "CPU", RenderTestBlender.PROBE, "CPU", "CPU", "CPU"
        }), "three failures in a row, then the chunks start on the CPU");
    }

    [Test]
    public async Task AGpuThatStoppedWorkingIsLeftAloneAtOnceTest()
    {
        var blender = Node((RenderDevice.OPTIX, RenderTestBlenderOutcome.Stalls));

        await RunAsync(blender);
        await RunAsync(blender);

        Assert.That(blender.Attempts, Is.EqualTo(new[] { RenderTestBlender.PROBE, "CPU", "CPU" }), "it took its twenty minutes once");
    }

    [Test]
    public async Task MemoryIsTheScenesNeedAndNoFailureOfTheGpuTest()
    {
        var blender = Node((RenderDevice.OPTIX, RenderTestBlenderOutcome.OutOfMemory));

        for (var chunk = 0; chunk < 4; chunk++)
            await RunAsync(blender);

        Assert.That(blender.Attempts.Count(attempt => attempt == RenderTestBlender.PROBE), Is.EqualTo(4), "the next scene may fit");
    }

    [Test]
    public async Task ACpuThatFailsTooIsAFaultTest()
    {
        var blender = Node((RenderDevice.METAL, RenderTestBlenderOutcome.Crashes), (RenderDevice.CPU, RenderTestBlenderOutcome.Crashes));

        var result = await RunAsync(blender);

        Assert.Multiple(() =>
        {
            Assert.That(blender.Attempts, Is.EqualTo(new[] { RenderTestBlender.PROBE, "CPU" }));
            Assert.That(result.Fault, Is.EqualTo(RenderAnnotatedFault.BLENDER_FAILED));
            Assert.That(result.ImagesBlobId, Is.EqualTo(Guid.Empty));
            Assert.That(result.AnnotationsBlobId, Is.EqualTo(Guid.Empty));
        });
        AssertNothingLeft();
    }

    [Test]
    public async Task ASceneTheConfigurationRefusesIsNotTriedOnAnotherDeviceTest()
    {
        var blender = Node((RenderDevice.OPTIX, RenderTestBlenderOutcome.RefusesLayers), (RenderDevice.CUDA, RenderTestBlenderOutcome.Renders));

        var first = await RunAsync(blender);
        await RunAsync(blender);

        Assert.Multiple(() =>
        {
            Assert.That(first.Fault, Is.EqualTo(RenderAnnotatedFault.INDEX_MISSING));
            Assert.That(blender.Attempts, Is.EqualTo(new[] { RenderTestBlender.PROBE, RenderTestBlender.PROBE }),
                "one render a chunk, and the backend is not remembered as bad");
        });
    }

    #endregion

    #region Structural Check Tests

    [TestCase(RenderDevice.OPTIX)]
    [TestCase(RenderDevice.CPU)]
    public async Task EveryStructuralCheckRunsWhateverRenderedTheFrameTest(object device)
    {
        var exrs = new Dictionary<int, string> { [2] = "crafted-not-integral.exr", [3] = "crafted-out-of-range.exr" };
        var blender = new RenderTestBlender(new Dictionary<RenderDevice, RenderTestBlenderOutcome> { [(RenderDevice)device] = RenderTestBlenderOutcome.Renders }, exrs);

        var result = await RunAsync(blender);

        Assert.Multiple(() =>
        {
            Assert.That(blender.Attempts, Has.Count.EqualTo(1), "a frame's status is the frame's, not a failure of the device");
            Assert.That(Statuses(result), Is.EqualTo(new[]
            {
                RenderAnnotationStatus.OK, RenderAnnotationStatus.INDEX_NOT_INTEGRAL, RenderAnnotationStatus.INDEX_OUT_OF_RANGE
            }));
        });
    }

    #endregion

    #region Anonymity Tests

    [Test]
    public async Task NothingTheNodeSendsSaysWhatRenderedItTest()
    {
        var cpu = await RunAsync(Node());
        foreach (var device in new[] { RenderDevice.OPTIX, RenderDevice.CUDA, RenderDevice.HIP, RenderDevice.METAL })
        {
            BlenderDeviceLadder.ForgetBackends();
            var gpu = await RunAsync(Node((device, RenderTestBlenderOutcome.Renders)));
            AssertSameAnswer(gpu, cpu);

            // The rows' text and every word of the result; the archive is the CPU node's, byte for byte.
            var sent = Encoding.UTF8.GetString(Blob(gpu.AnnotationsBlobId)) + JsonSerializer.Serialize(gpu);
            foreach (var word in DEVICE_WORDS)
                Assert.That(sent, Does.Not.Contain(word).IgnoreCase, $"the node's answer says {word}");
        }
    }

    [Test]
    public async Task TheLogOfAFallbackNamesNoPathTest()
    {
        await RunAsync(Node((RenderDevice.OPTIX, RenderTestBlenderOutcome.Crashes)));

        Assert.Multiple(() =>
        {
            Assert.That(m_logger.Lines, Has.Some.Contains("retrying on CPU"));
            Assert.That(m_logger.Lines, Has.All.Contains(RenderAnnotator.LOG_PREFIX), "every line says which activity logged it");
            foreach (var value in new[] { m_root, m_root.Replace('\\', '/'), "outwit-device-", Environment.MachineName, Environment.UserName })
                Assert.That(m_logger.Lines, Has.None.Contains(value).IgnoreCase, $"a line names {value}");
        });
    }

    #endregion

    #region Tools

    private static RenderTestBlender Node(params (RenderDevice Device, RenderTestBlenderOutcome Outcome)[] devices)
    {
        return new RenderTestBlender(devices.ToDictionary(item => item.Device, item => item.Outcome));
    }

    private async Task<RenderAnnotatedBatchData> RunAsync(RenderTestBlender blender)
    {
        var scene = Path.Combine(m_root, "scene.blend");
        await File.WriteAllTextAsync(scene, string.Empty);

        var options = new RenderOptionsData { ResolutionX = RenderTestBlender.SIZE, ResolutionY = RenderTestBlender.SIZE, Samples = 4 };
        var batch = new RenderTaskBatchData
        {
            SceneBlobId = m_blobs.RegisterExistingFile(scene),
            Options = options,
            Tasks = FRAMES.Select(frame => new RenderTaskData { Frame = frame, TaskIndex = frame - 1, Options = options }).ToList()
        };

        var annotator = new RenderAnnotator(m_blobs, new WitTempStorageDefault(m_root), m_logger, () => blender.RunAsync);
        return await annotator.AnnotateAsync(batch, Guid.NewGuid(), CancellationToken.None);
    }

    /// <summary>
    /// Two results hold the same answer: every member but the ids of the scene and the blobs, and both blobs byte
    /// for byte.
    /// </summary>
    private void AssertSameAnswer(RenderAnnotatedBatchData result, RenderAnnotatedBatchData expected)
    {
        Assert.Multiple(() =>
        {
            Assert.That(Text(result), Is.EqualTo(Text(expected)), "the result");
            Assert.That(Blob(result.AnnotationsBlobId), Is.EqualTo(Blob(expected.AnnotationsBlobId)), "the rows");
            Assert.That(Blob(result.ImagesBlobId), Is.EqualTo(Blob(expected.ImagesBlobId)), "the archive");
        });
    }

    private static string Text(RenderAnnotatedBatchData result)
    {
        return JsonSerializer.Serialize(result)
            .Replace(result.SceneBlobId.ToString(), "scene", StringComparison.Ordinal)
            .Replace(result.ImagesBlobId.ToString(), "images", StringComparison.Ordinal)
            .Replace(result.AnnotationsBlobId.ToString(), "annotations", StringComparison.Ordinal);
    }

    private string[] Statuses(RenderAnnotatedBatchData result)
    {
        return Encoding.UTF8.GetString(Blob(result.AnnotationsBlobId))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => JsonDocument.Parse(line).RootElement.GetProperty("status").GetString()!)
            .ToArray();
    }

    private byte[] Blob(Guid id)
    {
        return File.ReadAllBytes(m_blobs.GetStoredPath(id));
    }

    private void AssertNothingLeft()
    {
        Assert.That(Directory.GetDirectories(m_root, "annotated_*", SearchOption.AllDirectories), Is.Empty, "the chunk's folder is gone");
    }

    #endregion
}
