using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// The command line of <c>Render.FrameBatch.Annotated</c> and the Python it carries: the persistent batch
/// with the scene's Python off and every stamp off first; Cycles, on the device every Cycles batch takes (the
/// node's GPU when it has one, or what the fallback ladder asks for); a multilayer EXR, half, ZIP, with the
/// object index; the denoiser set either way; the dither 0; one rendered view layer; the PNG from
/// the compositor's File Output node, its item created first, no Group Output, 8-bit RGB; every pin checked
/// before the render; and no path and no double quote in any line.
/// </summary>
[TestFixture]
public sealed class RenderAnnotatedCommandLineTests
{
    #region Constants

    // The longest command line Windows takes (CreateProcess), its terminator included.
    private const int WINDOWS_COMMAND_LINE = 32767;

    #endregion

    #region Command Line Tests

    [Test]
    public void TheCommandLineIsThePersistentBatchWithItsPinsTest()
    {
        var args = RenderAnnotatedCommandLine.Build("/scenes/a.blend", 33, 64, "/work/exr/f_", Options(denoise: false), forcedDevice: null);
        var stamps = BlenderRenderArgsBuilder.BuildPythonExecArgument(BlenderStampScript.BuildSuppressionPython());

        Assert.Multiple(() =>
        {
            Assert.That(args, Does.StartWith("-b --disable-autoexec \"/scenes/a.blend\" -E CYCLES -o \"/work/exr/f_\" -F OPEN_EXR_MULTILAYER "));
            Assert.That(args, Does.EndWith(" -s 33 -e 64 -a"));
            Assert.That(args.IndexOf(stamps, StringComparison.Ordinal), Is.GreaterThan(0), "the stamps go off");
            Assert.That(args.IndexOf("--python-expr", args.IndexOf(stamps, StringComparison.Ordinal) + 1, StringComparison.Ordinal),
                Is.GreaterThan(args.IndexOf(stamps, StringComparison.Ordinal)), "in a script of their own, before the configuration");
            Assert.That(args, Does.Not.Contain("--python-exit-code").And.Not.Contain(" -y"), "no scene Python is let run");
        });
    }

    [Test]
    public void TheCommandLineFitsInWindowsTest()
    {
        var folder = "C:\\" + new string('d', 240) + "\\";
        var options = Options(denoise: true);
        options.ResolutionX = options.ResolutionY = options.Samples = int.MaxValue;

        var args = RenderAnnotatedCommandLine.Build(folder + "a.blend", 1_000_000_000, 1_000_000_063, folder + "f_", options, forcedDevice: null);

        // Blender's own path goes before it.
        Assert.That(args, Has.Length.LessThan(WINDOWS_COMMAND_LINE - 1024));
    }

    [Test]
    public void TheTaskOptionsArePinnedTest()
    {
        var pinned = RenderAnnotatedCommandLine.PinOptions(new RenderOptionsData
        {
            Engine = RenderEngine.Eevee, Format = RenderFormat.PNG, ColorDepth = RenderColorDepth.ThirtyTwo, PassObjectIndex = false, Samples = 9, Denoise = true
        });

        Assert.Multiple(() =>
        {
            Assert.That(pinned.Engine, Is.EqualTo(RenderEngine.Cycles));
            Assert.That(pinned.Format, Is.EqualTo(RenderFormat.EXRMultiLayer));
            Assert.That(pinned.ColorDepth, Is.EqualTo(RenderColorDepth.Default), "half");
            Assert.That(pinned.PassObjectIndex, Is.True);
            Assert.That(pinned.Samples, Is.EqualTo(9), "the task's samples stay");
            Assert.That(pinned.Denoise, Is.True, "the task's denoiser stays");
        });
    }

    #endregion

    #region Python Tests

    [Test]
    public void TheConfigurationPinsCyclesAndTheMultilayerExrTest()
    {
        var lines = Lines(denoise: false);

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("scene.render.engine = 'CYCLES'"));
            Assert.That(lines, Does.Contain("    _outwit_image.file_format = 'OPEN_EXR_MULTILAYER'"));
            Assert.That(lines, Does.Contain("    _outwit_image.exr_codec = 'ZIP'"));
            Assert.That(lines, Does.Contain("    scene.render.image_settings.color_depth = '16'"));
            Assert.That(lines, Does.Contain("        _outwit_layer.use_pass_object_index = True"));
            Assert.That(lines, Does.Contain("scene.cycles.samples = 4"));
            Assert.That(lines, Does.Contain("scene.render.resolution_x = 256"));
            Assert.That(lines, Does.Contain("scene.render.resolution_y = 128"));
            Assert.That(lines, Does.Contain("scene.render.resolution_percentage = 100"));
            Assert.That(lines, Does.Contain("scene.render.dither_intensity = 0.0"));
        });
    }

    [Test]
    public void TheFirstAttemptProbesTheDeviceAsEveryCyclesBatchDoesTest()
    {
        var lines = Lines(denoise: false);

        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.Some.Contains("compute_device_type"), "the node's GPU backends are probed");
            Assert.That(lines, Does.Contain("        scene.cycles.device = 'GPU'"), "and the one found is used");
            Assert.That(lines, Has.None.Contains("Annotated frames render on the CPU"));
        });
    }

    [Test]
    public void TheDeviceLinesAreThoseOfTheOtherCyclesBatchesTest([Values(null, "CPU", "OPTIX", "CUDA", "HIP", "METAL")] string? device)
    {
        var forced = device == null ? (RenderDevice?)null : Enum.Parse<RenderDevice>(device);
        var expected = BlenderRenderArgsBuilder.BuildDeviceConfigurationPython(RenderEngine.Cycles, forced);
        var lines = Lines(denoise: false, forced);
        var start = lines.IndexOf("scene.render.engine = 'CYCLES'") - 2;
        var batch = BlenderFrameCommandLine.BuildFrameRangeArgs("a.blend", 1, 2, "f_", RenderAnnotatedCommandLine.PinOptions(Options(denoise: false)), forced);
        var inBatch = string.Join("\\n", expected.Select(line => line.Replace("'", "\\'")));

        Assert.Multiple(() =>
        {
            Assert.That(lines.Skip(start).Take(expected.Count), Is.EqualTo(expected), "the device configuration, whole and in order");
            Assert.That(batch, Does.Contain(inBatch), "Render.FrameBatch carries the same lines");
            Assert.That(lines.Skip(start + expected.Count), Has.None.Contains("cycles.device = "), "nothing after it sets the device");
            Assert.That(lines[start + expected.Count], Is.EqualTo(forced == RenderDevice.CPU
                ? "_outwit_device = 'CPU'"
                : "_outwit_device = 'CPU' if selected_backend == 'CPU' else 'GPU'"));
            Assert.That(lines, Does.Contain("    ('device', scene.cycles.device == _outwit_device),"), "the scene holds the device that was selected");
        });
    }

    [Test]
    public void EverySampleFromTheFirstIsRenderedWhateverTheSceneSaysTest()
    {
        var lines = Lines(denoise: false);

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("for _outwit_name, _outwit_value in (('use_sample_subset', False), ('time_limit', 0.0), ('use_layer_samples', 'IGNORE')):"),
                "the index comes with the first sample, and the samples are the ones the task names");
            Assert.That(lines, Has.Some.StartsWith("    ('sampling', not bool(getattr(scene.cycles, 'use_sample_subset', False))"), "and what was set is checked");
        });
    }

    [TestCase(false, "False")]
    [TestCase(true, "True")]
    public void TheDenoiserIsSetExplicitlyEitherWayTest(bool denoise, string python)
    {
        var lines = Lines(denoise);

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain($"scene.cycles.use_denoising = {python}"));
            Assert.That(lines, Does.Contain($"    ('denoise', bool(scene.cycles.use_denoising) == {python}),"));
        });
    }

    [Test]
    public void ThePngComesFromTheFileOutputNodeTest()
    {
        var lines = Lines(denoise: false);

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("    _outwit_output = _outwit_tree.nodes.new('CompositorNodeOutputFile')"));
            Assert.That(lines, Does.Contain("            _outwit_items.new('RGBA', 'Image')"), "Blender 5.1: the node's item first");
            Assert.That(lines, Does.Contain("    _outwit_format.file_format = 'PNG'"));
            Assert.That(lines, Does.Contain("    _outwit_format.color_mode = 'RGB'"));
            Assert.That(lines, Does.Contain("    _outwit_format.color_depth = '8'"));
            Assert.That(lines, Does.Contain("    _outwit_tree.links.new(_outwit_images[0], _outwit_inputs[0])"));
            Assert.That(lines, Does.Contain("        _outwit_output.file_name = 'png_'"));
            Assert.That(lines.Any(line => line.Contains("GroupOutput", StringComparison.Ordinal) || line.Contains("Composite'", StringComparison.Ordinal)),
                Is.False, "no Group Output: it would add a part to the EXR");
            Assert.That(lines, Does.Contain("_outwit_png_dir = os.path.join(os.path.dirname(bpy.path.abspath(scene.render.filepath)), 'png', '')"),
                "the PNG folder is found beside the -o base, not named");
        });
    }

    [Test]
    public void OneRenderedLayerOrBlenderEndsBeforeTheRenderTest()
    {
        var lines = Lines(denoise: false);
        var check = lines.IndexOf("if len(_outwit_layers) != 1:");

        Assert.Multiple(() =>
        {
            Assert.That(check, Is.GreaterThan(0));
            Assert.That(lines[check + 1], Is.EqualTo("    print('OUTWIT_ANNOTATED_REFUSED=layers')"));
            Assert.That(lines[check + 3], Is.EqualTo("    os._exit(4)"));
            Assert.That(lines.IndexOf("_outwit_refused.extend(name for name, held in _outwit_checks if not held)"), Is.GreaterThan(check), "then every pin is checked");
            Assert.That(lines[^3], Does.StartWith("print('OUTWIT_ANNOTATED_SIZE='"));
            Assert.That(lines[^2], Is.EqualTo("print('OUTWIT_ANNOTATED_BLENDER=' + bpy.app.version_string)"));
        });
    }

    [Test]
    public void NoLineHasADoubleQuoteOrAPathTest()
    {
        var lines = Lines(denoise: true);

        Assert.Multiple(() =>
        {
            Assert.That(lines, Has.None.Contains("\""), "the lines travel inside a quoted command-line argument");
            Assert.That(lines, Has.None.Contains("/work").And.None.Contains("\\\\").And.None.Contains(":\\"), "no path of the node");
        });
    }

    #endregion

    #region Tools

    private static RenderOptionsData Options(bool denoise)
    {
        return new RenderOptionsData { Samples = 4, ResolutionX = 256, ResolutionY = 128, Denoise = denoise };
    }

    private static List<string> Lines(bool denoise, RenderDevice? forcedDevice = null)
    {
        return RenderAnnotatedCommandLine.BuildConfigurationPython(RenderAnnotatedCommandLine.PinOptions(Options(denoise)), forcedDevice).ToList();
    }

    #endregion
}
