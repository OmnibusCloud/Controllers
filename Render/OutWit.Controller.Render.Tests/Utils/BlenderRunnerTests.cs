using System.Runtime.InteropServices;
using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;
using OutWit.Controller.Render.Variables;

namespace OutWit.Controller.Render.Tests.Utils;

[TestFixture]
public class BlenderRunnerTests
{
    #region Fields

    private string m_testDir = null!;

    #endregion

    #region Setup

    [SetUp]
    public void SetUp()
    {
        m_testDir = Path.Combine(Path.GetTempPath(), $"witcloud_blender_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(m_testDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(m_testDir))
            Directory.Delete(m_testDir, recursive: true);
    }

    #endregion

    #region Availability Tests

    [Test]
    public void IsAvailableReturnsFalseForMissingBlenderTest()
    {
        var runner = new BlenderRunner(m_testDir, NullLogger.Instance);
        Assert.That(runner.IsAvailable, Is.False);
    }

    [Test]
    public void IsAvailableReturnsTrueWhenBlenderExistsTest()
    {
        var blenderPath = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? Path.Combine(m_testDir, "blender.exe")
            : Path.Combine(m_testDir, "blender");

        File.WriteAllText(blenderPath, "fake blender");

        var runner = new BlenderRunner(m_testDir, NullLogger.Instance);
        Assert.That(runner.IsAvailable, Is.True);
    }

    #endregion

    #region Format Mapping Tests

    [TestCase(RenderFormat.PNG, "PNG", ".png")]
    [TestCase(RenderFormat.EXR, "OPEN_EXR", ".exr")]
    [TestCase(RenderFormat.JPEG, "JPEG", ".jpg")]
    [TestCase(RenderFormat.TIFF, "TIFF", ".tif")]
    [TestCase(RenderFormat.WEBP, "WEBP", ".webp")]
    [TestCase(RenderFormat.EXRMultiLayer, "OPEN_EXR_MULTILAYER", ".exr")]
    public void FormatMapsToBlenderTokenAndExtensionTest(RenderFormat format, string token, string extension)
    {
        Assert.That(BlenderRenderArgsBuilder.FormatToBlenderArg(format), Is.EqualTo(token));
        Assert.That(BlenderRenderArgsBuilder.FormatToExtension(format), Is.EqualTo(extension));
    }

    [Test]
    public void EveryRenderFormatHasExplicitMappingsTest()
    {
        // Guards against adding an enum member without wiring its mappings — the switch defaults
        // would silently fall back to PNG, which is exactly the silent-wrong-format failure mode
        // the curated format work removed.
        foreach (var format in Enum.GetValues<RenderFormat>().Where(value => value != RenderFormat.PNG))
        {
            Assert.That(BlenderRenderArgsBuilder.FormatToBlenderArg(format), Is.Not.EqualTo("PNG"),
                $"{format} fell through to the PNG default token");
            Assert.That(BlenderRenderArgsBuilder.FormatToExtension(format), Is.Not.EqualTo(".png"),
                $"{format} fell through to the PNG default extension");
        }
    }

    #endregion

    #region Image Output (scene fidelity) Tests

    [Test]
    public void ImageOutputDefaultPngForcesRgbTest()
    {
        var lines = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(
            new RenderOptionsData { Format = RenderFormat.PNG });

        // Legacy behaviour preserved: default options still force RGB for PNG, nothing else.
        // The assignment is guarded (try/except) since 1.19.0 — not every mode is valid for every
        // format and Blender raises on an unsupported value.
        Assert.That(lines, Is.EqualTo(new[]
        {
            "try:",
            "    scene.render.image_settings.color_mode = 'RGB'",
            "except (TypeError, ValueError):",
            "    pass"
        }));
    }

    [Test]
    public void ImageOutputDefaultExrLeavesSceneTest()
    {
        var lines = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(
            new RenderOptionsData { Format = RenderFormat.EXR });

        // Legacy behaviour preserved: EXR is left to the scene (no overrides).
        Assert.That(lines, Is.Empty);
    }

    [Test]
    public void ImageOutputRgbaEnablesAlphaTest()
    {
        var lines = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(
            new RenderOptionsData { Format = RenderFormat.PNG, ColorMode = RenderColorMode.RGBA });

        Assert.That(lines, Does.Contain("    scene.render.image_settings.color_mode = 'RGBA'"));
        Assert.That(lines, Has.None.Contains("'RGB'"));
    }

    [Test]
    public void ImageOutputFilmTransparencyIsHonoredTest()
    {
        var transparent = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(
            new RenderOptionsData { Format = RenderFormat.PNG, FilmTransparent = RenderFilmTransparency.Transparent });
        var opaque = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(
            new RenderOptionsData { Format = RenderFormat.PNG, FilmTransparent = RenderFilmTransparency.Opaque });
        var legacy = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(
            new RenderOptionsData { Format = RenderFormat.PNG });

        Assert.That(transparent, Does.Contain("scene.render.film_transparent = True"));
        Assert.That(opaque, Does.Contain("scene.render.film_transparent = False"));
        // Default must NOT touch the scene's film_transparent.
        Assert.That(legacy, Has.None.Contains("film_transparent"));
    }

    [Test]
    public void ImageOutputColorDepthIsGuardedTest()
    {
        var lines = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(
            new RenderOptionsData { Format = RenderFormat.PNG, ColorDepth = RenderColorDepth.Sixteen });

        Assert.That(lines, Does.Contain("    scene.render.image_settings.color_depth = '16'"));
        Assert.That(lines, Does.Contain("try:"));

        var legacy = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(
            new RenderOptionsData { Format = RenderFormat.PNG });
        Assert.That(legacy, Has.None.Contains("color_depth"));
    }

    #endregion

    #region Requirement Attribute Tests

    [Test]
    public void RenderFrameActivityHasResourceRequirementsTest()
    {
        var activityType = typeof(OutWit.Controller.Render.Activities.WitActivityRenderFrame);
        var attributes = activityType.GetCustomAttributes(typeof(Engine.Data.Attributes.RequiresResourcesAttribute), false);

        Assert.That(attributes, Has.Length.EqualTo(1));

        var requirement = (Engine.Data.Attributes.RequiresResourcesAttribute)attributes[0];
        Assert.That(requirement.MinRamMb, Is.GreaterThanOrEqualTo(4096));
        Assert.That(requirement.MinTempStorageMb, Is.GreaterThanOrEqualTo(10240));
        Assert.That(requirement.RequiresLocalAccess, Is.True,
            "Render.Frame writes a Python script + rendered output to the local temp/cache dir, so it must declare RequiresLocalAccess.");
    }

    [TestCase(typeof(OutWit.Controller.Render.Activities.WitActivityRenderFrame))]
    [TestCase(typeof(OutWit.Controller.Render.Activities.WitActivityRenderFrameCycles))]
    [TestCase(typeof(OutWit.Controller.Render.Activities.WitActivityRenderFrameEevee))]
    [TestCase(typeof(OutWit.Controller.Render.Activities.WitActivityRenderFrameGreasePencil))]
    [TestCase(typeof(OutWit.Controller.Render.Activities.WitActivityRenderBuildBlendFromRefs))]
    [TestCase(typeof(OutWit.Controller.Render.Activities.WitActivityRenderValidateBlend))]
    [TestCase(typeof(OutWit.Controller.Render.Activities.WitActivityRenderSplitTiles))]
    [TestCase(typeof(OutWit.Controller.Render.Activities.WitActivityRenderCollectTiles))]
    [TestCase(typeof(OutWit.Controller.Render.Activities.WitActivityRenderEncodeVideo))]
    public void RenderActivityDeclaresRequiresLocalAccessTest(Type activityType)
    {
        // Activities listed here invoke Blender / ffmpeg with a temp Python or
        // command script, or stage intermediate output files on disk during
        // execution. The scheduler must refuse to dispatch them to nodes
        // whose user has denied filesystem access (IsLocalAccessAllowed=false).
        var attributes = activityType.GetCustomAttributes(typeof(Engine.Data.Attributes.RequiresResourcesAttribute), false);
        Assert.That(attributes, Has.Length.EqualTo(1),
            $"{activityType.Name} must carry [RequiresResources(RequiresLocalAccess = true)] — it writes temp files at runtime.");

        var requirement = (Engine.Data.Attributes.RequiresResourcesAttribute)attributes[0];
        Assert.That(requirement.RequiresLocalAccess, Is.True,
            $"{activityType.Name} should declare RequiresLocalAccess = true.");
    }

    [Test]
    public void RenderFrameActivityAllowsDesktopOsOnlyTest()
    {
        var activityType = typeof(OutWit.Controller.Render.Activities.WitActivityRenderFrame);
        var osAttributes = activityType.GetCustomAttributes(typeof(Engine.Data.Attributes.RequiresOsAttribute), false);

        Assert.That(osAttributes, Has.Length.EqualTo(1));

        var requirement = (Engine.Data.Attributes.RequiresOsAttribute)osAttributes[0];
        Assert.That(requirement.Platform, Does.Contain("Windows"));
        Assert.That(requirement.Platform, Does.Contain("Linux"));
        Assert.That(requirement.Platform, Does.Contain("OSX"));
        Assert.That(requirement.Platform, Does.Not.Contain("Android"));
    }

    [Test]
    public void RenderFrameActivityCanRunInParallelOnClientTest()
    {
        var activityType = typeof(OutWit.Controller.Render.Activities.WitActivityRenderFrame);
        var parallelAttrs = activityType.GetCustomAttributes(
            typeof(Engine.Data.Attributes.CanRunInParallelOnClientAttribute), false);

        Assert.That(parallelAttrs, Has.Length.EqualTo(1));

        var attr = (Engine.Data.Attributes.CanRunInParallelOnClientAttribute)parallelAttrs[0];
        Assert.That(attr.CanRunInParallel, Is.False,
            "Render.Frame should NOT run in parallel on client — Blender captures all CPU/GPU resources");
    }

    [Test]
    public void RenderFrameActivityHasNoGpuRequirementTest()
    {
        var activityType = typeof(OutWit.Controller.Render.Activities.WitActivityRenderFrame);
        var gpuAttributes = activityType.GetCustomAttributes(typeof(Engine.Data.Attributes.RequiresGpuAttribute), false);

        Assert.That(gpuAttributes, Is.Empty, "Render.Frame should not require GPU — CPU rendering is supported");
    }

    [TestCase(RenderEngine.Cycles, "CYCLES")]
    [TestCase(RenderEngine.Eevee, "BLENDER_EEVEE_NEXT")]
    [TestCase(RenderEngine.GreasePencil, "BLENDER_EEVEE_NEXT")]
    public void BlenderRunnerMapsRenderEngineToExpectedBlenderArgumentTest(RenderEngine engine, string expectedArgument)
    {
        // The argument-mapping helper was extracted from BlenderRunner into the
        // pure static BlenderRenderArgsBuilder class. Call it directly — no
        // reflection — since the helper is now internal-public surface.
        var actualArgument = BlenderRenderArgsBuilder.GetBlenderEngineArgument(engine);

        Assert.That(actualArgument, Is.EqualTo(expectedArgument));
    }

    [Test]
    public void BlenderRunnerBuildFailureMessagePrefersStdoutSceneErrorOverPythonWarningTest()
    {
        var method = typeof(BlenderRunner).GetMethod(
            "BuildFailureMessage",
            BindingFlags.Static | BindingFlags.NonPublic);

        Assert.That(method, Is.Not.Null, "Blender failure-message helper was not found.");

        var resultType = typeof(BlenderRunner).Assembly.GetType("OutWit.Controller.Render.Utils.RenderBlenderInvocationResult");
        Assert.That(resultType, Is.Not.Null, "Blender invocation result type was not found.");

        var result = Activator.CreateInstance(resultType!);
        Assert.That(result, Is.Not.Null, "Blender invocation result instance could not be created.");
        resultType!.GetProperty("ExitCode")!.SetValue(result, 1);
        resultType.GetProperty("Stdout")!.SetValue(result, "00:00.438  reports          | ERROR Cannot render, no camera");
        resultType.GetProperty("Stderr")!.SetValue(result, "Unable to find the Python binary, the multiprocessing module may not be functional!");

        var failureMessage = method!.Invoke(null, [result]) as string;

        Assert.That(failureMessage, Is.EqualTo("Cannot render, no camera"));
    }

    [Test]
    public void BlenderRunnerBuildFailureMessageIncludesDistinctStdoutAndStderrDetailsTest()
    {
        var method = typeof(BlenderRunner).GetMethod(
            "BuildFailureMessage",
            BindingFlags.Static | BindingFlags.NonPublic);

        Assert.That(method, Is.Not.Null, "Blender failure-message helper was not found.");

        var resultType = typeof(BlenderRunner).Assembly.GetType("OutWit.Controller.Render.Utils.RenderBlenderInvocationResult");
        Assert.That(resultType, Is.Not.Null, "Blender invocation result type was not found.");

        var result = Activator.CreateInstance(resultType!);
        Assert.That(result, Is.Not.Null, "Blender invocation result instance could not be created.");
        resultType!.GetProperty("ExitCode")!.SetValue(result, 1);
        resultType.GetProperty("Stdout")!.SetValue(result, "00:00.438  reports          | ERROR Cannot render, no camera");
        resultType.GetProperty("Stderr")!.SetValue(result, "Traceback: something else failed");

        var failureMessage = method!.Invoke(null, [result]) as string;

        Assert.That(failureMessage, Is.EqualTo("Cannot render, no camera | stderr: Traceback: something else failed"));
    }

    #endregion
}
