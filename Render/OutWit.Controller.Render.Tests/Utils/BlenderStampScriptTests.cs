using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// The metadata fields of a rendered file go off in every shape of render the controller starts: the
/// single frame and the tile (<c>-f</c>), the persistent batch (<c>-s/-e/-a</c>), on every engine and
/// device, and the node benchmark. No Blender is launched here; the render-metadata workflow renders
/// with the pinned Blender and reads the files.
/// </summary>
[TestFixture]
public sealed class BlenderStampScriptTests
{
    #region Constants

    private const string BLEND_PATH = "/work/scene.blend";

    private const string OUTPUT_BASE = "/work/out/render_";

    #endregion

    #region Fields

    private string m_testDir = null!;

    #endregion

    #region Setup

    [SetUp]
    public void SetUp()
    {
        m_testDir = Path.Combine(Path.GetTempPath(), $"witcloud_stamp_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(m_testDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(m_testDir))
            Directory.Delete(m_testDir, recursive: true);
    }

    #endregion

    #region Script Tests

    [Test]
    public void SuppressionScriptEnumeratesStampFieldsFromRnaTest()
    {
        var script = string.Join("\n", BlenderStampScript.BuildSuppressionPython());

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Contain("settings.bl_rna.properties"));
            Assert.That(script, Does.Contain("p.identifier.startswith('use_stamp')"));
            Assert.That(script, Does.Contain("p.type == 'BOOLEAN'"));
            Assert.That(script, Does.Contain("setattr(settings, name, False)"));
            Assert.That(script, Does.Contain("settings.metadata_input = 'SCENE'"));
            Assert.That(script, Does.Contain("for _outwit_scene in bpy.data.scenes:"));
        });
    }

    [Test]
    public void SuppressionScriptEndsBlenderWhenAFieldStaysOnTest()
    {
        var lines = BlenderStampScript.BuildSuppressionPython();
        var refusedLine = IndexOf(lines, BlenderStampScript.REFUSED_MARKER);
        var exitLine = IndexOf(lines, $"os._exit({BlenderStampScript.REFUSED_EXIT_CODE})");
        var offLine = IndexOf(lines, BlenderStampScript.OFF_MARKER);

        Assert.Multiple(() =>
        {
            Assert.That(refusedLine, Is.GreaterThanOrEqualTo(0));
            Assert.That(exitLine, Is.GreaterThan(refusedLine));
            Assert.That(offLine, Is.GreaterThan(exitLine));
        });
    }

    [Test]
    public void SuppressionScriptFitsInsideTheQuotedArgumentTest()
    {
        var script = string.Join("\n", BlenderStampScript.BuildSuppressionPython());
        var argument = BlenderRenderArgsBuilder.BuildPythonExecArgument(BlenderStampScript.BuildSuppressionPython());

        Assert.Multiple(() =>
        {
            Assert.That(script, Does.Not.Contain("\""));
            Assert.That(script, Does.Not.Contain("\\"));
            Assert.That(argument.Count(character => character == '"'), Is.EqualTo(2));
        });
    }

    #endregion

    #region Shape Tests

    [Test]
    public void FrameArgsSwitchStampsOffBeforeTheRenderTest(
        [Values] RenderEngine engine,
        [Values] RenderFormat format,
        [Values(null, "CPU", "OPTIX")] string? device,
        [Values] bool tiled)
    {
        var options = CreateOptions(engine, format);
        var task = tiled
            ? new RenderTaskData { Frame = 1, TileMinX = 0.5f, TileMaxX = 1f, Options = options }
            : null;

        var args = BlenderRunner.BuildFrameArgs(BLEND_PATH, 1, OUTPUT_BASE, options, task, ToDevice(device));

        AssertStampsOffBefore(args, " -f 1");
    }

    [Test]
    public void FrameRangeArgsSwitchStampsOffBeforeTheRenderTest(
        [Values] RenderEngine engine,
        [Values] RenderFormat format,
        [Values(null, "CPU", "OPTIX")] string? device)
    {
        var options = CreateOptions(engine, format);

        var args = BlenderRunner.BuildFrameRangeArgs(BLEND_PATH, 1, 8, OUTPUT_BASE, options, ToDevice(device));

        AssertStampsOffBefore(args, " -s 1 -e 8 -a");
    }

    [Test]
    public void BenchmarkScriptSwitchesStampsOffBeforeTheRenderTest([Values] RenderEngine engine)
    {
        var lines = BlenderBenchmarkScript.BuildScript(engine, 4, 64, 2, 4, 1, 1.0, 4);
        var suppression = BlenderStampScript.BuildSuppressionPython();
        var start = IndexOfBlock(lines, suppression);
        var firstRender = IndexOf(lines, "bpy.ops.render.render(");

        Assert.Multiple(() =>
        {
            Assert.That(start, Is.GreaterThanOrEqualTo(0), "The benchmark script must carry the suppression lines as one block.");
            Assert.That(firstRender, Is.GreaterThan(start));
            Assert.That(IndexOf(lines, "scene.render.use_stamp"), Is.EqualTo(-1), "Nothing may switch a field back on.");
        });
    }

    #endregion

    #region Runner Tests

    [Test]
    public void InvocationResultReadsTheRefusedMarkerTest()
    {
        var runner = new BlenderRunner(m_testDir, NullLogger.Instance);
        var method = typeof(BlenderRunner).GetMethod("ParseInvocationResult", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null);

        var stdout = $"Read blend\n{BlenderStampScript.REFUSED_MARKER}Scene:use_stamp_hostname,Scene:metadata_input\n";
        var result = (RenderBlenderInvocationResult)method!.Invoke(runner, [BlenderStampScript.REFUSED_EXIT_CODE, stdout, string.Empty])!;

        Assert.That(result.StampsRefused, Is.EqualTo("Scene:use_stamp_hostname,Scene:metadata_input"));
    }

    [Test]
    public void FailureMessageNamesTheRefusedFieldsTest()
    {
        var method = typeof(BlenderRunner).GetMethod("BuildFailureMessage", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null);

        var result = new RenderBlenderInvocationResult
        {
            ExitCode = BlenderStampScript.REFUSED_EXIT_CODE,
            Stdout = "00:00.438  reports          | ERROR Cannot render, no camera",
            StampsRefused = "Scene:use_stamp"
        };

        var message = (string)method!.Invoke(null, [result])!;

        Assert.That(message, Is.EqualTo(BlenderStampScript.BuildRefusedMessage("Scene:use_stamp")));
    }

    [Test]
    public async Task RefusedRenderIsNotRetriedOnAnotherDeviceTest()
    {
        var runner = new BlenderRunner(m_testDir, NullLogger.Instance);
        var method = typeof(BlenderRunner).GetMethod("RenderWithDeviceFallbackAsync", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null);

        var attempts = new List<RenderDevice?>();
        Func<RenderDevice?, Task<RenderBlenderInvocationResult>> runAttempt = device =>
        {
            attempts.Add(device);
            return Task.FromResult(new RenderBlenderInvocationResult
            {
                ExitCode = BlenderStampScript.REFUSED_EXIT_CODE,
                StampsRefused = "Scene:use_stamp",
                AvailableGpuBackends = [RenderDevice.CUDA]
            });
        };

        var task = (Task<RenderBlenderInvocationResult>)method!.Invoke(
            runner, [RenderEngine.Cycles, runAttempt, (Action)(() => { }), "render frame 1"])!;
        var result = await task;

        Assert.Multiple(() =>
        {
            Assert.That(attempts, Has.Count.EqualTo(1));
            Assert.That(result.StampsRefused, Is.EqualTo("Scene:use_stamp"));
        });
    }

    #endregion

    #region Tools

    private static void AssertStampsOffBefore(string args, string renderArgument)
    {
        var stampArgument = BlenderRenderArgsBuilder.BuildPythonExecArgument(BlenderStampScript.BuildSuppressionPython());
        var stampIndex = args.IndexOf(stampArgument, StringComparison.Ordinal);
        var configIndex = args.IndexOf("--python-expr", stampIndex + 1, StringComparison.Ordinal);
        var renderIndex = args.IndexOf(renderArgument, StringComparison.Ordinal);

        Assert.Multiple(() =>
        {
            Assert.That(stampIndex, Is.GreaterThan(0), "The command line must carry the suppression script.");
            Assert.That(args.IndexOf(stampArgument, stampIndex + 1, StringComparison.Ordinal), Is.EqualTo(-1));
            Assert.That(configIndex, Is.GreaterThan(stampIndex), "The suppression script runs before the configuration script.");
            Assert.That(renderIndex, Is.GreaterThan(configIndex), "Both scripts run before the render.");
            Assert.That(args, Does.Not.Contain("use_stamp = True").And.Not.Contain("use_stamp_hostname = True"));
        });
    }

    private static RenderOptionsData CreateOptions(RenderEngine engine, RenderFormat format)
    {
        return new RenderOptionsData
        {
            Engine = engine,
            Format = format,
            Samples = 16,
            ResolutionX = 64,
            ResolutionY = 64,
            Denoise = true
        };
    }

    private static RenderDevice? ToDevice(string? device)
    {
        return device == null ? null : Enum.Parse<RenderDevice>(device);
    }

    private static int IndexOf(IReadOnlyList<string> lines, string fragment)
    {
        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index].Contains(fragment, StringComparison.Ordinal))
                return index;
        }

        return -1;
    }

    private static int IndexOfBlock(IReadOnlyList<string> lines, IReadOnlyList<string> block)
    {
        for (var start = 0; start + block.Count <= lines.Count; start++)
        {
            if (block.Select((line, offset) => lines[start + offset] == line).All(match => match))
                return start;
        }

        return -1;
    }

    #endregion
}
