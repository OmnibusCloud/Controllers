using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// The render side of the Render Blender check: the Blender the controller pins renders the fixed rig of
/// <c>ObjectIndex/make_index_rig.py</c> through the controller's own command lines and Python with
/// <see cref="RenderFormat.EXRMultiLayer"/> and <see cref="RenderOptionsData.PassObjectIndex"/> on, reads
/// the rig's driven values as a node evaluates them, and runs <c>Render.ValidateBlend</c>'s validation on
/// it. It leaves the files for <c>ObjectIndex/check_object_index.py</c> (the file's shape, the index
/// digests held per operating system, the driven values, the inventory) and for
/// <c>Metadata/check_render_metadata.py</c> (nothing of the runner in the files).
///
/// Cases: a persistent batch of frames 1..4 (half float, the default), a single frame (frame 2) and a
/// batch of one frame at 32-bit (frame 3). The rig lies in a work folder under the user's home, as a
/// node's work copy does, so a path of it in any output would carry the user's name too.
///
/// It runs only where the render-blender workflow asks for it: <c>OUTWIT_RENDER_INDEX_OUT</c> names the
/// folder for the files (without it every case is ignored and no Blender starts), and
/// <c>OUTWIT_RENDER_INDEX_CYCLES_CPU</c> (set to 1) renders through the controller's CPU command line,
/// the rung its device fallback ends on, for a runner whose GPU Cycles may pick but cannot use.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class BlenderRunnerObjectIndexTests
{
    #region Constants

    private const string OUT_VARIABLE = "OUTWIT_RENDER_INDEX_OUT";

    private const string CYCLES_CPU_VARIABLE = "OUTWIT_RENDER_INDEX_CYCLES_CPU";

    private const string RIG_SCRIPT_SUBPATH = "Render/OutWit.Controller.Render.Tests/ObjectIndex/make_index_rig.py";

    private const string LABEL_SCRIPT_SUBPATH = "Render/OutWit.Controller.Render.Tests/ObjectIndex/make_label_rig.py";

    private const string DRIVER_SCRIPT_SUBPATH = "Render/OutWit.Controller.Render.Tests/ObjectIndex/make_driver_rig.py";

    private const string DRIVEN_SCRIPT_SUBPATH = "Render/OutWit.Controller.Render.Tests/ObjectIndex/read_driven.py";

    private const string BATCH = "index-batch";

    private const string STILL = "index-still";

    private const string FLOAT = "index-float";

    private const int SIZE = 64;

    private const int SAMPLES = 16;

    private const int FIRST_FRAME = 1;

    private const int LAST_FRAME = 4;

    private static readonly TimeSpan BLENDER_TIMEOUT = TimeSpan.FromMinutes(10);

    private static readonly JsonSerializerOptions JSON_OPTIONS = new() { WriteIndented = true };

    private static readonly string[] PLANNED = [BATCH, STILL, FLOAT];

    #endregion

    #region Fields

    private readonly List<Dictionary<string, object?>> m_cases = [];

    private string? m_outDir;

    private string? m_rootDir;

    private string m_workDir = string.Empty;

    private string m_blendPath = string.Empty;

    private string m_solutionRoot = string.Empty;

    private BlenderRunner m_runner = null!;

    private string m_blenderVersion = string.Empty;

    private bool m_onCpu;

    #endregion

    #region Setup

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        var outDir = Environment.GetEnvironmentVariable(OUT_VARIABLE);
        if (string.IsNullOrWhiteSpace(outDir))
            Assert.Ignore($"{OUT_VARIABLE} is not set: only the render-blender workflow renders these cases.");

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
        m_rootDir = Path.Combine(home, $"outwit-render-index-{Guid.NewGuid():N}");
        m_workDir = Path.Combine(m_rootDir, "work");
        Directory.CreateDirectory(m_workDir);
        m_blendPath = Path.Combine(m_workDir, "index.blend");

        m_blenderVersion = await m_runner.GetVersionAsync();

        var startInfo = CreateBlenderStartInfo();
        foreach (var argument in new[]
                 {
                     "-b", "--factory-startup", "--python-exit-code", "1", "--python", Script(RIG_SCRIPT_SUBPATH), "--",
                     m_blendPath, Path.Combine(m_rootDir, "elsewhere", "missing_absolute.png")
                 })
            startInfo.ArgumentList.Add(argument);

        var (exitCode, output) = await RunBlenderAsync(startInfo);
        Assert.That(exitCode, Is.EqualTo(0), $"The rig was not built:\n{Tail(output)}");

        WriteManifest();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        if (m_outDir == null || m_rootDir == null)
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
    public async Task BatchRendersTheObjectIndexTest()
    {
        await RenderCaseAsync(BATCH, FIRST_FRAME, LAST_FRAME, RenderColorDepth.Default, batch: true);
    }

    [Test]
    public async Task SingleFrameRendersTheObjectIndexTest()
    {
        await RenderCaseAsync(STILL, 2, 2, RenderColorDepth.Default, batch: false);
    }

    [Test]
    public async Task FloatDepthRendersTheObjectIndexTest()
    {
        await RenderCaseAsync(FLOAT, 3, 3, RenderColorDepth.ThirtyTwo, batch: true);
    }

    #endregion

    #region Scene Tests

    [Test]
    public async Task DrivenValuesAreReadAsOnANodeTest()
    {
        // As the controller runs Blender on a node: the user's preferences, and --disable-autoexec, so no
        // script of the scene runs.
        var startInfo = CreateBlenderStartInfo();
        foreach (var argument in new[]
                 {
                     "-b", BlenderRenderArgsBuilder.DISABLE_AUTOEXEC, m_blendPath, "--python-exit-code", "1", "--python", Script(DRIVEN_SCRIPT_SUBPATH), "--",
                     Path.Combine(m_outDir!, "driven.json"), FIRST_FRAME.ToString(), LAST_FRAME.ToString()
                 })
            startInfo.ArgumentList.Add(argument);

        var (exitCode, output) = await RunBlenderAsync(startInfo);

        Assert.That(exitCode, Is.EqualTo(0), $"The driven values were not read:\n{Tail(output)}");
        Assert.That(File.Exists(Path.Combine(m_outDir!, "driven.json")), Is.True);
    }

    [Test]
    public async Task ValidateBlendReportsTheInventoryTest()
    {
        using var timeout = new CancellationTokenSource(BLENDER_TIMEOUT);
        var validation = await m_runner.ValidateBlendDetailedAsync(m_blendPath, timeout.Token);

        // As Render.ValidateBlend returns it.
        await File.WriteAllTextAsync(Path.Combine(m_outDir!, "validate.json"), JsonSerializer.Serialize(validation));

        Assert.That(validation.SceneEngine, Is.EqualTo("CYCLES"));
        Assert.That(validation.Objects, Is.Not.Empty);

        // The rig's own settings (make_index_rig.py): frames 1..4 at the default step, 64x64 at 100 %, 16 Cycles samples.
        Assert.That((validation.FrameStart, validation.FrameEnd, validation.FrameStep), Is.EqualTo(((int?)FIRST_FRAME, (int?)LAST_FRAME, (int?)1)));
        Assert.That((validation.ResolutionX, validation.ResolutionY, validation.ResolutionPercentage), Is.EqualTo(((int?)SIZE, (int?)SIZE, (int?)100)));
        Assert.That(validation.CyclesSamples, Is.EqualTo(SAMPLES));
        Assert.That(validation.Warnings, Has.None.Contains(BlenderValidationLabelsScript.SUBJECT), "a sharp, opaque scene without copies: its labels are exact");
        Assert.That(validation.Warnings, Has.None.Contains(BlenderValidationDriversScript.SUBJECT), "no driver of it reads what another one sets");
        foreach (var message in validation.Issues.Concat(validation.Warnings))
        {
            Assert.That(message, Does.Not.Contain(m_rootDir!), "A message names the work folder.");
            Assert.That(message, Does.Not.Contain(m_rootDir!.Replace('\\', '/')), "A message names the work folder.");
        }
    }

    [Test]
    public async Task ValidateBlendNamesWhatLabelsDoNotFollowTest()
    {
        var (validation, said) = await ValidateRigAsync("labels.blend", LABEL_SCRIPT_SUBPATH, BlenderValidationLabelsScript.SUBJECT);

        Assert.Multiple(() =>
        {
            Assert.That(validation.IsValid, Is.True, string.Join(" ", validation.Issues));
            Assert.That(said, Has.Count.EqualTo(5), string.Join("\n", said));
            Assert.That(said, Has.One.StartsWith("Camera 'Lens' has depth of field"));
            Assert.That(said, Has.One.StartsWith("The scene has motion blur"));
            Assert.That(said, Has.One.StartsWith("Object 'Mug' is rendered as several copies"));
            Assert.That(said, Has.One.StartsWith("Material 'Veil' can be half-transparent"));
            Assert.That(said, Has.One.StartsWith("Material 'Leaf' can be half-transparent"));
            Assert.That(validation.Objects.Single(me => me.Name == "Mug").PassIndex, Is.EqualTo(5), "labelled, and in no list of the scene's objects");
        });
    }

    [Test]
    public async Task ValidateBlendNamesTheDriversThatMayRunTooEarlyTest()
    {
        var (validation, said) = await ValidateRigAsync("drivers.blend", DRIVER_SCRIPT_SUBPATH, BlenderValidationDriversScript.SUBJECT);

        Assert.Multiple(() =>
        {
            Assert.That(validation.IsValid, Is.True, string.Join(" ", validation.Issues));
            Assert.That(said, Has.Count.EqualTo(3), string.Join("\n", said));
            Assert.That(said, Has.One.StartsWith("Custom property objects[\"Box\"][\"place\"] is set by a driver"));
            Assert.That(said, Has.One.StartsWith("Custom property objects[\"Box\"][\"shade\"] is set by a driver"));
            Assert.That(said, Has.One.StartsWith("Custom property scenes[\"Scene\"][\"tilt\"] is set by a driver"));
            Assert.That(validation.ScriptedDrivers, Is.Empty, "all of them are simple expressions");
        });
    }

    #endregion

    #region Tools

    /// <summary>Builds a rig by its script and asks what the validation says of it on one subject.</summary>
    private async Task<(RenderValidateBlendData Validation, List<string> Said)> ValidateRigAsync(string name, string script, string subject)
    {
        var blend = Path.Combine(m_workDir, name);
        var startInfo = CreateBlenderStartInfo();
        foreach (var argument in new[] { "-b", "--factory-startup", "--python-exit-code", "1", "--python", Script(script), "--", blend })
            startInfo.ArgumentList.Add(argument);

        var (exitCode, output) = await RunBlenderAsync(startInfo);
        Assert.That(exitCode, Is.EqualTo(0), $"The rig {name} was not built:\n{Tail(output)}");

        using var timeout = new CancellationTokenSource(BLENDER_TIMEOUT);
        var validation = await m_runner.ValidateBlendDetailedAsync(blend, timeout.Token);
        var said = validation.Warnings.Where(me => me.Contains(subject, StringComparison.Ordinal)).ToList();
        TestContext.Progress.WriteLine(string.Join("\n", said));
        return (validation, said);
    }

    private async Task RenderCaseAsync(string name, int firstFrame, int lastFrame, RenderColorDepth depth, bool batch)
    {
        var options = new RenderOptionsData
        {
            Engine = RenderEngine.Cycles,
            Format = RenderFormat.EXRMultiLayer,
            ColorDepth = depth,
            PassObjectIndex = true,
            Samples = SAMPLES,
            ResolutionX = SIZE,
            ResolutionY = SIZE
        };

        var caseDir = Path.Combine(m_workDir, "out", name);
        Directory.CreateDirectory(caseDir);

        using var timeout = new CancellationTokenSource(BLENDER_TIMEOUT);
        IReadOnlyList<(int Frame, string Path)> rendered;
        try
        {
            rendered = m_onCpu
                ? await RenderCommandLineAsync(caseDir, firstFrame, lastFrame, options, batch)
                : await RenderThroughRunnerAsync(caseDir, firstFrame, lastFrame, options, batch, timeout.Token);
        }
        catch (OperationCanceledException)
        {
            Assert.Fail($"{name}: no render within {BLENDER_TIMEOUT.TotalMinutes:0} minutes.");
            throw;
        }

        var files = new List<string>();
        foreach (var (frame, path) in rendered)
        {
            Assert.That(File.Exists(path), Is.True, $"{name}: no file at {path}");

            var fileName = $"{name}-{frame:D4}.exr";
            File.Copy(path, Path.Combine(m_outDir!, fileName), overwrite: true);
            files.Add(fileName);
        }

        m_cases.Add(new Dictionary<string, object?>
        {
            ["name"] = name,
            ["engine"] = RenderEngine.Cycles.ToString(),
            ["format"] = RenderFormat.EXRMultiLayer.ToString(),
            ["shape"] = "multilayer",
            ["scene"] = "index",
            ["pair"] = null,
            ["depth"] = depth == RenderColorDepth.ThirtyTwo ? "32" : "16",
            ["device"] = m_onCpu ? "CPU" : "as the controller picks",
            ["files"] = files
        });
        WriteManifest();
    }

    private async Task<IReadOnlyList<(int Frame, string Path)>> RenderThroughRunnerAsync(
        string caseDir, int firstFrame, int lastFrame, RenderOptionsData options, bool batch, CancellationToken token)
    {
        if (!batch)
        {
            var path = await m_runner.RenderFrameAsync(m_blendPath, firstFrame, Path.Combine(caseDir, "render_"), options, token);
            return [(firstFrame, path)];
        }

        var tasks = Enumerable.Range(firstFrame, lastFrame - firstFrame + 1)
            .Select(frame => new RenderTaskData { Frame = frame, TaskIndex = frame - firstFrame, Options = options })
            .ToList();

        var results = await m_runner.RenderFrameBatchAsync(m_blendPath, tasks, caseDir, options, token);
        return results.Select(result => (result.Task.Frame, result.RenderedPath)).ToList();
    }

    /// <summary>
    /// The controller's own command line for the case, run here as a process on the CPU.
    /// </summary>
    private async Task<IReadOnlyList<(int Frame, string Path)>> RenderCommandLineAsync(
        string caseDir, int firstFrame, int lastFrame, RenderOptionsData options, bool batch)
    {
        var extension = BlenderRenderArgsBuilder.FormatToExtension(options.Format);
        var outputBase = Path.Combine(caseDir, batch ? "f_" : "render_");
        var args = batch
            ? BlenderRunner.BuildFrameRangeArgs(m_blendPath, firstFrame, lastFrame, outputBase, options, RenderDevice.CPU)
            : BlenderRunner.BuildFrameArgs(m_blendPath, firstFrame, outputBase, options, null, RenderDevice.CPU);
        Assert.That(args, Does.Contain(" -F OPEN_EXR_MULTILAYER "));

        var startInfo = CreateBlenderStartInfo();
        startInfo.Arguments = args;

        var (exitCode, output) = await RunBlenderAsync(startInfo);
        Assert.That(exitCode, Is.EqualTo(0), $"The render failed:\n{Tail(output)}");

        return Enumerable.Range(firstFrame, lastFrame - firstFrame + 1)
            .Select(frame => (frame, $"{outputBase}{frame:D4}{extension}"))
            .ToList();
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

    private static async Task<(int ExitCode, string Output)> RunBlenderAsync(ProcessStartInfo startInfo)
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
            if (line.StartsWith("OUTWIT_RENDER", StringComparison.Ordinal)
                || line.StartsWith("RENDER_INDEX", StringComparison.Ordinal))
                TestContext.Progress.WriteLine(line.TrimEnd());
        }

        return (process.ExitCode, output);
    }

    private void WriteManifest()
    {
        if (m_outDir == null)
            return;

        var manifest = new Dictionary<string, object?>
        {
            ["blender"] = m_blenderVersion,
            ["rootDir"] = m_rootDir,
            ["workDir"] = m_workDir,
            ["homeDir"] = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ["tempDir"] = Path.GetTempPath(),
            ["blendFiles"] = new[] { m_blendPath },
            ["engines"] = new[] { RenderEngine.Cycles.ToString() },
            ["planned"] = PLANNED,
            ["cases"] = m_cases
        };

        File.WriteAllText(Path.Combine(m_outDir, "manifest.json"), JsonSerializer.Serialize(manifest, JSON_OPTIONS));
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
