using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

[TestFixture]
public sealed class RenderOutputPassPreflightTests
{
    #region Rule Tests

    [Test]
    public void MultiLayerCyclesWithObjectIndexPassesTest()
    {
        Assert.That(RenderOutputPassPreflight.Evaluate(Options(RenderFormat.EXRMultiLayer, RenderEngine.Cycles, pass: true)), Is.Empty);
    }

    [TestCase(RenderFormat.PNG)]
    [TestCase(RenderFormat.EXR)]
    [TestCase(RenderFormat.JPEG)]
    [TestCase(RenderFormat.TIFF)]
    [TestCase(RenderFormat.WEBP)]
    public void ObjectIndexWithoutMultiLayerIsRefusedWithItsWordTest(RenderFormat format)
    {
        var issues = RenderOutputPassPreflight.Evaluate(Options(format, RenderEngine.Cycles, pass: true));

        Assert.That(issues, Has.Count.EqualTo(1));
        Assert.That(issues[0], Does.StartWith(RenderOutputPassPreflight.OBJECT_INDEX_NEEDS_MULTILAYER + ": "));
    }

    [TestCase(RenderEngine.Eevee)]
    [TestCase(RenderEngine.GreasePencil)]
    public void ObjectIndexWithoutCyclesIsRefusedWithItsWordTest(RenderEngine engine)
    {
        var issues = RenderOutputPassPreflight.Evaluate(Options(RenderFormat.EXRMultiLayer, engine, pass: true));

        Assert.That(issues, Has.Count.EqualTo(1));
        Assert.That(issues[0], Does.StartWith(RenderOutputPassPreflight.OBJECT_INDEX_NEEDS_CYCLES + ": "));
    }

    [Test]
    public void ObjectIndexWithNeitherGetsBothWordsTest()
    {
        var issues = RenderOutputPassPreflight.Evaluate(Options(RenderFormat.PNG, RenderEngine.Eevee, pass: true));

        Assert.That(issues.Select(Word), Is.EqualTo(new[]
        {
            RenderOutputPassPreflight.OBJECT_INDEX_NEEDS_MULTILAYER,
            RenderOutputPassPreflight.OBJECT_INDEX_NEEDS_CYCLES
        }));
    }

    [Test]
    public void MultiLayerWithEightBitsIsRefusedWithItsWordTest()
    {
        var options = Options(RenderFormat.EXRMultiLayer, RenderEngine.Cycles, pass: false);
        options.ColorDepth = RenderColorDepth.Eight;

        var issues = RenderOutputPassPreflight.Evaluate(options);

        Assert.That(issues.Select(Word), Is.EqualTo(new[] { RenderOutputPassPreflight.MULTILAYER_DEPTH_EIGHT }));
    }

    [TestCase(RenderEngine.Eevee)]
    [TestCase(RenderEngine.GreasePencil)]
    public void MultiLayerWithoutThePassIsFineOnEveryEngineTest(RenderEngine engine)
    {
        Assert.That(RenderOutputPassPreflight.Evaluate(Options(RenderFormat.EXRMultiLayer, engine, pass: false)), Is.Empty);
    }

    [Test]
    public void LegacyOptionsEarnNothingTest()
    {
        Assert.That(RenderOutputPassPreflight.Evaluate(new RenderOptionsData()), Is.Empty);
        Assert.That(RenderOutputPassPreflight.Evaluate(new RenderOptionsData { Format = RenderFormat.EXR, ColorDepth = RenderColorDepth.Eight }), Is.Empty);
    }

    #endregion

    #region Evaluator Tests

    [Test]
    public void FramesPreflightCarriesTheWordsTest()
    {
        var result = RenderPreflightEvaluator.EvaluateFrames(1, 4, Options(RenderFormat.PNG, RenderEngine.Eevee, pass: true), Diagnostics());

        Assert.That(result.CanRender, Is.False);
        Assert.That(result.Issues.Select(Word), Is.EquivalentTo(new[]
        {
            RenderOutputPassPreflight.OBJECT_INDEX_NEEDS_MULTILAYER,
            RenderOutputPassPreflight.OBJECT_INDEX_NEEDS_CYCLES
        }));
    }

    [Test]
    public void FramesPreflightAcceptsMultiLayerWithThePassTest()
    {
        var result = RenderPreflightEvaluator.EvaluateFrames(1, 4, Options(RenderFormat.EXRMultiLayer, RenderEngine.Cycles, pass: true), Diagnostics());

        Assert.That(result.Issues, Is.Empty);
        Assert.That(result.CanRender, Is.True);
    }

    [Test]
    public void TiledAndVideoPreflightsKeepMultiLayerOutTest()
    {
        var options = Options(RenderFormat.EXRMultiLayer, RenderEngine.Cycles, pass: true);

        var tiled = RenderPreflightEvaluator.EvaluateStillTiled(2, 2, options, new TileOptionsData(), Diagnostics());
        var video = RenderPreflightEvaluator.EvaluateVideo(options, new VideoOptionsData { FrameRate = 24 }, Diagnostics());

        Assert.That(tiled.CanRender, Is.False);
        Assert.That(tiled.Issues, Has.Some.Contains("PNG and JPEG only"));
        Assert.That(video.CanRender, Is.False);
        Assert.That(video.Issues, Has.Some.Contains("PNG and JPEG frame formats only"));
    }

    #endregion

    #region Tools

    private static RenderOptionsData Options(RenderFormat format, RenderEngine engine, bool pass)
    {
        return new RenderOptionsData
        {
            Format = format,
            Engine = engine,
            ResolutionX = 64,
            ResolutionY = 64,
            PassObjectIndex = pass
        };
    }

    private static RenderRuntimeDiagnosticsData Diagnostics()
    {
        return new RenderRuntimeDiagnosticsData
        {
            BlenderAvailable = true,
            FfmpegAvailable = true,
            FfprobeAvailable = true,
            SupportsCenterPriorityCrop = true,
            SupportsAlphaBlend = true
        };
    }

    private static string Word(string issue)
    {
        var colon = issue.IndexOf(':');
        return colon < 0 ? issue : issue[..colon];
    }

    #endregion
}
