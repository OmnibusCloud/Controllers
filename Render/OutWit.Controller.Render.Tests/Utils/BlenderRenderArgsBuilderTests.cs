using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// The generated Python of the multilayer EXR (<see cref="RenderFormat.EXRMultiLayer"/>), the object
/// index pass (<see cref="RenderOptionsData.PassObjectIndex"/>) and the device selection, line by line. What
/// Blender makes of it is held by the render-blender workflow.
/// </summary>
[TestFixture]
public sealed class BlenderRenderArgsBuilderTests
{
    #region Constants

    private const string MEDIA_TYPE_LINE = "        _outwit_image.media_type = 'MULTI_LAYER_IMAGE'";

    private const string FILE_FORMAT_LINE = "    _outwit_image.file_format = 'OPEN_EXR_MULTILAYER'";

    private const string CODEC_LINE = "    _outwit_image.exr_codec = 'ZIP'";

    private const string PASS_LINE = "        _outwit_layer.use_pass_object_index = True";

    #endregion

    #region Multilayer Tests

    [Test]
    public void MultiLayerSetsMediaTypeBeforeFormatThenZipCodecTest()
    {
        var lines = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(MultiLayer()).ToList();

        var mediaType = lines.IndexOf(MEDIA_TYPE_LINE);
        var fileFormat = lines.IndexOf(FILE_FORMAT_LINE);
        var codec = lines.IndexOf(CODEC_LINE);
        var depth = lines.IndexOf("    scene.render.image_settings.color_depth = '16'");

        Assert.That(mediaType, Is.GreaterThanOrEqualTo(0), "The media type is not set.");
        Assert.That(fileFormat, Is.GreaterThan(mediaType), "The format must follow the media type (Blender 5 offers it only then).");
        Assert.That(codec, Is.GreaterThan(fileFormat), "The codec must follow the format.");
        Assert.That(depth, Is.GreaterThan(codec), "The depth must follow the format.");
    }

    [Test]
    public void MultiLayerStepsAreEachGuardedTest()
    {
        var lines = BlenderRenderArgsBuilder.BuildMultiLayerFormatPython();

        // Three guarded steps: a refusal never skips the rest of the configuration.
        Assert.That(lines.Count(line => line == "try:"), Is.EqualTo(3));
        Assert.That(lines.Count(line => line.StartsWith("except (", StringComparison.Ordinal)), Is.EqualTo(3));
        Assert.That(lines[1], Is.EqualTo("try:"));
        Assert.That(lines[2], Does.Contain("bl_rna.properties['media_type'].enum_items.keys()"));
    }

    [TestCase(RenderColorDepth.Default, "16")]
    [TestCase(RenderColorDepth.Sixteen, "16")]
    [TestCase(RenderColorDepth.Eight, "16")]
    [TestCase(RenderColorDepth.ThirtyTwo, "32")]
    public void MultiLayerDepthIsHalfUnlessThirtyTwoTest(RenderColorDepth depth, string expected)
    {
        var options = MultiLayer();
        options.ColorDepth = depth;

        var lines = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(options);

        Assert.That(lines.Where(line => line.Contains("color_depth", StringComparison.Ordinal)),
            Is.EqualTo(new[] { $"    scene.render.image_settings.color_depth = '{expected}'" }));
    }

    [Test]
    public void MultiLayerLeavesColourModeToTheSceneByDefaultTest()
    {
        var lines = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(MultiLayer());

        Assert.That(lines, Has.None.Contains("color_mode"));
        Assert.That(lines, Has.None.Contains("film_transparent"));
    }

    [Test]
    public void SingleLayerExrGetsNoCodecNorMediaTypeTest()
    {
        var lines = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(
            new RenderOptionsData { Format = RenderFormat.EXR, Engine = RenderEngine.Cycles, PassObjectIndex = false });

        Assert.That(lines, Is.Empty);
    }

    [Test]
    public void FormatsOtherThanMultiLayerAreUnchangedTest()
    {
        foreach (var format in Enum.GetValues<RenderFormat>().Where(value => value != RenderFormat.EXRMultiLayer))
        {
            var lines = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(
                new RenderOptionsData { Format = format, Engine = RenderEngine.Cycles });

            Assert.That(lines, Has.None.Contains("exr_codec"), format.ToString());
            Assert.That(lines, Has.None.Contains("media_type"), format.ToString());
            Assert.That(lines, Has.None.Contains("OPEN_EXR_MULTILAYER"), format.ToString());
        }
    }

    #endregion

    #region Object Index Tests

    [Test]
    public void ObjectIndexPassIsSwitchedOnForEveryViewLayerTest()
    {
        var lines = BlenderRenderArgsBuilder.BuildObjectIndexPassPython(MultiLayer());

        Assert.That(lines, Is.EqualTo(new[]
        {
            "for _outwit_layer in scene.view_layers:",
            "    try:",
            PASS_LINE,
            "    except (AttributeError, TypeError):",
            "        pass"
        }));
    }

    [Test]
    public void ObjectIndexPassFollowsTheFormatLinesTest()
    {
        var lines = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(MultiLayer()).ToList();

        Assert.That(lines.IndexOf(PASS_LINE), Is.GreaterThan(lines.IndexOf(CODEC_LINE)));
    }

    [TestCase(RenderEngine.Eevee)]
    [TestCase(RenderEngine.GreasePencil)]
    public void ObjectIndexPassIsCyclesOnlyTest(RenderEngine engine)
    {
        var options = MultiLayer();
        options.Engine = engine;

        Assert.That(BlenderRenderArgsBuilder.BuildObjectIndexPassPython(options), Is.Empty);
        Assert.That(BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(options), Has.None.Contains("use_pass_object_index"));
    }

    [Test]
    public void ObjectIndexPassIsOffByDefaultTest()
    {
        var options = MultiLayer();
        options.PassObjectIndex = false;

        Assert.That(BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(options), Has.None.Contains("use_pass_object_index"));
        Assert.That(BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(new RenderOptionsData()), Has.None.Contains("use_pass_object_index"));
    }

    #endregion

    #region Denoiser Tests

    [TestCase(false)]
    [TestCase(true)]
    public void DenoiserIsLeftAsTheOptionsSayTest(bool denoise)
    {
        var options = MultiLayer();
        options.Denoise = denoise;

        var image = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(options);
        var engine = BlenderRenderArgsBuilder.BuildEngineConfigurationPython(options);
        var legacy = BlenderRenderArgsBuilder.BuildEngineConfigurationPython(
            new RenderOptionsData { Engine = RenderEngine.Cycles, Samples = options.Samples, Denoise = denoise });

        // Neither the format nor the pass touches the denoiser; the engine lines are those of any Cycles render.
        Assert.That(image, Has.None.Contains("denois"));
        Assert.That(engine, Is.EqualTo(legacy));
        if (denoise)
            Assert.That(engine, Does.Contain("scene.cycles.use_denoising = True"));
        else
            Assert.That(engine, Has.None.Contains("use_denoising"));
    }

    #endregion

    #region Device Tests

    [Test]
    public void AVirtualMachinesGpuIsNeitherReportedNorSelectedTest()
    {
        var lines = BlenderRenderArgsBuilder.BuildDeviceConfigurationPython(RenderEngine.Cycles, forcedDevice: null);

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain(
                "    return getattr(device, 'type', 'CPU') != 'CPU' and 'paravirtual' not in str(getattr(device, 'name', '')).lower()"));
            Assert.That(lines.Count(line => line.Trim() == "gpu_devices = [device for device in devices if _outwit_is_gpu(device)]"), Is.EqualTo(2),
                "the report and the selection read the devices alike");
            Assert.That(lines, Does.Contain("            device.use = _outwit_is_gpu(device)"));
            Assert.That(lines.Count(line => line.Contains("'type'", StringComparison.Ordinal)), Is.EqualTo(1), "no other line tells a GPU");
        });
    }

    #endregion

    #region Command Line Tests

    [Test]
    public void BothCommandLinesAskForTheMultiLayerFileAndThePassTest()
    {
        var options = MultiLayer();
        var single = BlenderRunner.BuildFrameArgs("scene.blend", 3, "out_", options, null, null);
        var batch = BlenderRunner.BuildFrameRangeArgs("scene.blend", 1, 8, "f_", options, null);

        foreach (var args in new[] { single, batch })
        {
            Assert.That(args, Does.Contain(" -F OPEN_EXR_MULTILAYER "));
            Assert.That(args, Does.Contain("_outwit_image.exr_codec = \\'ZIP\\'"));
            Assert.That(args, Does.Contain("_outwit_layer.use_pass_object_index = True"));
            Assert.That(args, Does.Contain("color_depth = \\'16\\'"));
        }
    }

    [Test]
    public void GeneratedLinesHoldNoDoubleQuoteNorBackslashTest()
    {
        // They travel inside the quoted --python-expr argument of the command line.
        var lines = BlenderRenderArgsBuilder.BuildImageOutputConfigurationPython(MultiLayer());

        Assert.That(lines, Has.None.Contains("\""));
        Assert.That(lines, Has.None.Contains("\\"));
    }

    #endregion

    #region Tools

    private static RenderOptionsData MultiLayer()
    {
        return new RenderOptionsData
        {
            Format = RenderFormat.EXRMultiLayer,
            Engine = RenderEngine.Cycles,
            Samples = 16,
            ResolutionX = 64,
            ResolutionY = 64,
            PassObjectIndex = true
        };
    }

    #endregion
}
