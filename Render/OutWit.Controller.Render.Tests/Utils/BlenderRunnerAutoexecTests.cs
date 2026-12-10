using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// No Python a scene carries runs on a node, whatever the preferences of the node's user say. A node
/// user who has switched on "Auto Run Python Scripts" in their own Blender would otherwise let every
/// submitted .blend run its registered text scripts and Python drivers on their machine.
///
/// The fixture gives Blender a user configuration folder of its own (<c>BLENDER_USER_CONFIG</c>, under
/// the job's home) whose preferences allow scripts to run, and builds a scene
/// (<c>Autoexec/make_autoexec_scene.py</c>) with a registered text script that writes a marker file and a
/// Python driver that lifts a white plane out of the camera's view. A control run of plain Blender on that
/// scene, with those preferences, must show both running. Then every Blender command line of the
/// controller that opens a scene (a frame, a persistent batch, the validation, the resolution probe, the
/// simulation bake) must leave the marker unwritten and the plane where it is (a white frame); and the
/// controller's own scripts (<c>--python-expr</c>, <c>--python</c>) must still have run (the frame has the
/// options' size, not the scene's; the validation and the probe return their payloads).
///
/// It runs only where the render-metadata workflow asks for it: <c>OUTWIT_RENDER_AUTOEXEC_OUT</c> names
/// the folder for the files (without it every case is ignored and no Blender starts), and
/// <c>OUTWIT_RENDER_AUTOEXEC_CYCLES_CPU</c> (set to 1) renders through the controller's CPU command line,
/// for a runner whose GPU Cycles may pick but cannot use.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class BlenderRunnerAutoexecTests
{
    #region Constants

    private const string OUT_VARIABLE = "OUTWIT_RENDER_AUTOEXEC_OUT";

    private const string CYCLES_CPU_VARIABLE = "OUTWIT_RENDER_AUTOEXEC_CYCLES_CPU";

    private const string USER_CONFIG_VARIABLE = "BLENDER_USER_CONFIG";

    private const string SCENE_SCRIPT_SUBPATH = "Render/OutWit.Controller.Render.Tests/Autoexec/make_autoexec_scene.py";

    private const string PROBE_SCRIPT_SUBPATH = "Render/OutWit.Controller.Render.Tests/Autoexec/probe_autoexec.py";

    private const int OPTIONS_SIZE = 32;

    private const int SCENE_SIZE = 64;

    /// <summary>A frame whose mean channel value is above this shows the white plane; a black one is 0.</summary>
    private const double WHITE_FRAME_MEAN = 100.0;

    private const string ENABLE_AUTOEXEC_PREFERENCES =
        "import bpy\n"
        + "bpy.context.preferences.filepaths.use_scripts_auto_execute = True\n"
        + "try:\n"
        + "    bpy.context.preferences.is_dirty = True\n"
        + "except Exception:\n"
        + "    pass\n"
        + "bpy.ops.wm.save_userpref()\n"
        + "print('RENDER_AUTOEXEC_PREFERENCES=saved')\n";

    private static readonly TimeSpan BLENDER_TIMEOUT = TimeSpan.FromMinutes(10);

    #endregion

    #region Fields

    private string? m_outDir;

    private string? m_rootDir;

    private string? m_previousUserConfig;

    private string m_blendPath = string.Empty;

    private string m_markerPath = string.Empty;

    private string m_solutionRoot = string.Empty;

    private BlenderRunner m_runner = null!;

    private bool m_onCpu;

    #endregion

    #region Setup

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        var outDir = Environment.GetEnvironmentVariable(OUT_VARIABLE);
        if (string.IsNullOrWhiteSpace(outDir))
            Assert.Ignore($"{OUT_VARIABLE} is not set: only the render-metadata workflow runs these cases.");

        var solutionRoot = RenderTestAssetPaths.FindSolutionRoot();
        Assert.That(solutionRoot, Is.Not.Null, "The solution root was not found.");
        m_solutionRoot = solutionRoot!;

        var blenderDir = RenderTestAssetPaths.ResolveBlenderDir(m_solutionRoot);
        Assert.That(blenderDir, Is.Not.Null, "This platform has no packaged Blender.");

        m_runner = new BlenderRunner(blenderDir!, NullLogger.Instance);
        Assert.That(m_runner.IsAvailable, Is.True, $"No Blender under {blenderDir}.");

        m_onCpu = Environment.GetEnvironmentVariable(CYCLES_CPU_VARIABLE) == "1";
        m_outDir = Path.GetFullPath(outDir!);
        Directory.CreateDirectory(m_outDir);

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        m_rootDir = Path.Combine(home, $"outwit-render-autoexec-{Guid.NewGuid():N}");
        var configDir = Path.Combine(m_rootDir, "config");
        Directory.CreateDirectory(configDir);
        Directory.CreateDirectory(Path.Combine(m_rootDir, "work"));
        m_blendPath = Path.Combine(m_rootDir, "work", "autoexec.blend");
        m_markerPath = Path.Combine(m_rootDir, "autoexec-ran.txt");

        // Every Blender this process starts, the controller's included, reads these preferences.
        m_previousUserConfig = Environment.GetEnvironmentVariable(USER_CONFIG_VARIABLE);
        Environment.SetEnvironmentVariable(USER_CONFIG_VARIABLE, configDir);

        var (prefsExit, prefsOutput) = await RunBlenderAsync("-b", "--python-expr", ENABLE_AUTOEXEC_PREFERENCES);
        Assert.That(prefsExit, Is.EqualTo(0), $"The preferences were not saved:\n{Tail(prefsOutput)}");
        Assert.That(File.Exists(Path.Combine(configDir, "userpref.blend")), Is.True,
            $"Blender wrote no userpref.blend into {USER_CONFIG_VARIABLE}:\n{Tail(prefsOutput)}");

        var (sceneExit, sceneOutput) = await RunBlenderAsync(
            "-b", "--factory-startup", "--python-exit-code", "1", "--python", Script(SCENE_SCRIPT_SUBPATH), "--", m_blendPath, m_markerPath);
        Assert.That(sceneExit, Is.EqualTo(0), $"The scene was not built:\n{Tail(sceneOutput)}");
        Assert.That(File.Exists(m_markerPath), Is.False, "Building the scene ran its script.");

        await ControlAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        if (m_rootDir == null)
            return;

        Environment.SetEnvironmentVariable(USER_CONFIG_VARIABLE, m_previousUserConfig);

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
    public async Task SingleFrameRunsNoScenePythonTest()
    {
        var path = m_onCpu
            ? await RenderCommandLineAsync(BlenderRunner.BuildFrameArgs(m_blendPath, 1, OutputBase("frame"), Options(), null, RenderDevice.CPU), OutputBase("frame") + "0001.png")
            : await m_runner.RenderFrameAsync(m_blendPath, 1, OutputBase("frame"), Options());

        AssertNoScenePythonRan("the single-frame render");
        AssertWhiteFrameOfTheOptionsSize(path, "frame-0001.png");
    }

    [Test]
    public async Task PersistentBatchRunsNoScenePythonTest()
    {
        var caseDir = Path.Combine(m_rootDir!, "out", "batch");
        Directory.CreateDirectory(caseDir);
        var options = Options();
        IReadOnlyList<string> paths;
        if (m_onCpu)
        {
            var outputBase = Path.Combine(caseDir, "f_");
            await RenderCommandLineAsync(BlenderRunner.BuildFrameRangeArgs(m_blendPath, 1, 2, outputBase, options, RenderDevice.CPU), outputBase + "0001.png");
            paths = [outputBase + "0001.png", outputBase + "0002.png"];
        }
        else
        {
            var tasks = new List<RenderTaskData>
            {
                new() { Frame = 1, TaskIndex = 0, Options = options },
                new() { Frame = 2, TaskIndex = 1, Options = options }
            };
            paths = (await m_runner.RenderFrameBatchAsync(m_blendPath, tasks, caseDir, options)).Select(result => result.RenderedPath).ToList();
        }

        AssertNoScenePythonRan("the persistent-batch render");
        for (var i = 0; i < paths.Count; i++)
            AssertWhiteFrameOfTheOptionsSize(paths[i], $"batch-{i + 1:D4}.png");
    }

    #endregion

    #region Scene Tests

    [Test]
    public async Task ValidationRunsNoScenePythonTest()
    {
        var validation = await m_runner.ValidateBlendDetailedAsync(m_blendPath);

        AssertNoScenePythonRan("the validation");
        Assert.That(validation.Issues, Has.None.Contains("no structured diagnostics"),
            "The validation script (--python) did not run.");
        Assert.That(validation.Issues, Has.None.StartsWith("Blender could not validate"),
            $"Blender could not validate the scene: {string.Join(" | ", validation.Issues)}");
    }

    [Test]
    public async Task ResolutionProbeRunsNoScenePythonTest()
    {
        var (width, height) = await m_runner.GetSceneResolutionAsync(m_blendPath);

        AssertNoScenePythonRan("the scene-resolution probe");
        Assert.That((width, height), Is.EqualTo((SCENE_SIZE, SCENE_SIZE)), "The probe's own script (--python-expr) did not report the scene.");
    }

    [Test]
    public async Task SimulationBakeRunsNoScenePythonTest()
    {
        var copy = Path.Combine(m_rootDir!, "bake", "autoexec.blend");
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.Copy(m_blendPath, copy, overwrite: true);

        var result = await m_runner.BakeSimulationAsync(copy, 1, 2, 32);

        AssertNoScenePythonRan("the simulation bake");
        Assert.That(result.BakedAnything, Is.False, "The scene has no simulation to bake.");
    }

    #endregion

    #region Tools

    /// <summary>
    /// Plain Blender on the scene, with the preferences that allow scripts and without the controller's
    /// command line: the scene's Python must run, or the fixture proves nothing.
    /// </summary>
    private async Task ControlAsync()
    {
        var probePath = Path.Combine(m_outDir!, "control.json");
        var (exitCode, output) = await RunBlenderAsync(
            "-b", m_blendPath, "--python-exit-code", "1", "--python", Script(PROBE_SCRIPT_SUBPATH), "--", probePath);
        Assert.That(exitCode, Is.EqualTo(0), $"The control did not run:\n{Tail(output)}");

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(probePath));
        var root = document.RootElement;
        Assert.That(root.GetProperty("autoexec_preference").GetBoolean(), Is.True,
            "The preferences in BLENDER_USER_CONFIG do not allow scripts to run: the control proves nothing.");
        Assert.That(root.GetProperty("plane_z").GetDouble(), Is.EqualTo(10.0).Within(1e-6),
            "With scripts allowed, the scene's Python driver did not run in the control.");
        Assert.That(File.Exists(m_markerPath), Is.True,
            "With scripts allowed, the scene's registered script did not run in the control.");

        File.Copy(m_markerPath, Path.Combine(m_outDir!, "control-marker.txt"), overwrite: true);
        File.Delete(m_markerPath);
    }

    private void AssertNoScenePythonRan(string commandLine)
    {
        if (!File.Exists(m_markerPath))
            return;

        var text = File.ReadAllText(m_markerPath);
        File.Delete(m_markerPath);
        Assert.Fail($"The scene's registered script ran in {commandLine}: {text.Trim()}");
    }

    private void AssertWhiteFrameOfTheOptionsSize(string path, string copyName)
    {
        Assert.That(File.Exists(path), Is.True, $"No file at {path}");
        File.Copy(path, Path.Combine(m_outDir!, copyName), overwrite: true);

        using var image = Image.Load<Rgb24>(path);
        Assert.That((image.Width, image.Height), Is.EqualTo((OPTIONS_SIZE, OPTIONS_SIZE)),
            "The frame has the scene's size: the controller's configuration script (--python-expr) did not run.");

        double sum = 0;
        for (var y = 0; y < image.Height; y++)
        for (var x = 0; x < image.Width; x++)
        {
            var pixel = image[x, y];
            sum += (pixel.R + pixel.G + pixel.B) / 3.0;
        }

        var mean = sum / (image.Width * image.Height);
        Assert.That(mean, Is.GreaterThan(WHITE_FRAME_MEAN),
            $"The frame is dark (mean {mean:0.0}): the scene's Python driver ran and lifted the plane out of view.");
    }

    private RenderOptionsData Options()
    {
        return new RenderOptionsData
        {
            Engine = RenderEngine.Cycles,
            Format = RenderFormat.PNG,
            Samples = 1,
            ResolutionX = OPTIONS_SIZE,
            ResolutionY = OPTIONS_SIZE
        };
    }

    private string OutputBase(string name)
    {
        var dir = Path.Combine(m_rootDir!, "out", name);
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "render_");
    }

    /// <summary>
    /// The controller's own command line, run here as a process (the CPU rung of its device fallback).
    /// </summary>
    private async Task<string> RenderCommandLineAsync(string args, string expectedPath)
    {
        var startInfo = CreateBlenderStartInfo();
        startInfo.Arguments = args;

        var (exitCode, output) = await RunAsync(startInfo);
        Assert.That(exitCode, Is.EqualTo(0), $"The render failed:\n{Tail(output)}");
        return expectedPath;
    }

    private async Task<(int ExitCode, string Output)> RunBlenderAsync(params string[] arguments)
    {
        var startInfo = CreateBlenderStartInfo();
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        return await RunAsync(startInfo);
    }

    private ProcessStartInfo CreateBlenderStartInfo()
    {
        return new ProcessStartInfo
        {
            FileName = m_runner.BlenderExecutablePath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
    }

    private static async Task<(int ExitCode, string Output)> RunAsync(ProcessStartInfo startInfo)
    {
        using var process = Process.Start(startInfo)!;
        using var timeout = new CancellationTokenSource(BLENDER_TIMEOUT);

        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        var output = (await stdout) + (await stderr);
        foreach (var line in output.Split('\n'))
        {
            if (line.StartsWith("RENDER_AUTOEXEC", StringComparison.Ordinal))
                TestContext.Progress.WriteLine(line.TrimEnd());
        }

        return (process.ExitCode, output);
    }

    private string Script(string subpath)
    {
        return Path.Combine(m_solutionRoot, subpath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static string Tail(string text)
    {
        return text.Length <= 4000 ? text : text[^4000..];
    }

    #endregion
}
