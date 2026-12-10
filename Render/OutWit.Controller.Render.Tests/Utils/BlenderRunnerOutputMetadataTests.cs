using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// Renders a tiny scene whose every metadata field is switched ON through the controller's own
/// command lines and Python (<see cref="BlenderRunner"/>), and leaves the files for the byte-level
/// checker <c>Metadata/check_render_metadata.py</c>. The scene lies in a work folder under the user's
/// home, as a node's work copy does, so a file that carried its path would carry the user's name too.
///
/// Shapes: the single frame (<c>-f</c>), the tile (<c>-f</c> with a border), the persistent batch
/// (<c>-s/-e/-a</c>), and a multilayer EXR: the controller's own single-frame command line with its
/// <c>-F OPEN_EXR</c> turned into <c>-F OPEN_EXR_MULTILAYER</c>, the one format its options cannot ask
/// for. Each still PNG of the stamped scene has a pair rendered from the same scene with every field
/// off, so the checker can tell burnt-in text from none.
///
/// It runs only where the render-metadata workflow asks for it: <c>OUTWIT_RENDER_METADATA_OUT</c>
/// names the folder for the files (without it every case is ignored and no Blender starts),
/// <c>OUTWIT_RENDER_METADATA_ENGINES</c> the engines the machine can render, and
/// <c>OUTWIT_RENDER_METADATA_CYCLES_CPU</c> (set to 1) renders Cycles through the controller's CPU
/// command line, the rung its device fallback ends on, for a runner whose GPU Cycles may pick but
/// cannot use. When the folder is named, a missing Blender fails the fixture instead of skipping it.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class BlenderRunnerOutputMetadataTests
{
    #region Constants

    private const string OUT_VARIABLE = "OUTWIT_RENDER_METADATA_OUT";

    private const string ENGINES_VARIABLE = "OUTWIT_RENDER_METADATA_ENGINES";

    private const string CYCLES_CPU_VARIABLE = "OUTWIT_RENDER_METADATA_CYCLES_CPU";

    private const string SCENE_SCRIPT_SUBPATH = "Render/OutWit.Controller.Render.Tests/Metadata/make_stamped_scene.py";

    private const string STAMPED = "stamped";

    private const string PLAIN = "plain";

    private const string STILL = "still";

    private const string TILE = "tile";

    private const string BATCH = "batch";

    private const string MULTILAYER = "multilayer";

    private const int SIZE = 64;

    private const int SAMPLES = 4;

    private static readonly TimeSpan BLENDER_TIMEOUT = TimeSpan.FromMinutes(10);

    private static readonly JsonSerializerOptions JSON_OPTIONS = new() { WriteIndented = true };

    #endregion

    #region Fields

    private readonly List<Dictionary<string, object?>> m_cases = [];

    private string? m_outDir;

    private string? m_rootDir;

    private string m_workDir = string.Empty;

    private BlenderRunner m_runner = null!;

    private HashSet<RenderEngine> m_engines = [];

    private string m_blenderVersion = string.Empty;

    private bool m_cyclesOnCpu;

    #endregion

    #region Setup

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        var outDir = Environment.GetEnvironmentVariable(OUT_VARIABLE);
        if (string.IsNullOrWhiteSpace(outDir))
            Assert.Ignore($"{OUT_VARIABLE} is not set: only the render-metadata workflow renders these cases.");

        var solutionRoot = RenderTestAssetPaths.FindSolutionRoot();
        Assert.That(solutionRoot, Is.Not.Null, "The solution root was not found.");

        var blenderDir = RenderTestAssetPaths.ResolveBlenderDir(solutionRoot!);
        Assert.That(blenderDir, Is.Not.Null, "This platform has no packaged Blender.");

        m_runner = new BlenderRunner(blenderDir!, NullLogger.Instance);
        Assert.That(m_runner.IsAvailable, Is.True, $"No Blender under {blenderDir}.");

        m_engines = ParseEngines(Environment.GetEnvironmentVariable(ENGINES_VARIABLE));
        m_cyclesOnCpu = Environment.GetEnvironmentVariable(CYCLES_CPU_VARIABLE) == "1";
        m_outDir = Path.GetFullPath(outDir!);
        Directory.CreateDirectory(m_outDir);

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        m_rootDir = Path.Combine(home, $"outwit-render-metadata-{Guid.NewGuid():N}");
        m_workDir = Path.Combine(m_rootDir, "work");
        Directory.CreateDirectory(m_workDir);

        m_blenderVersion = await m_runner.GetVersionAsync();

        var script = Path.Combine(solutionRoot!, SCENE_SCRIPT_SUBPATH.Replace('/', Path.DirectorySeparatorChar));
        var startInfo = CreateBlenderStartInfo();
        foreach (var argument in new[]
                 {
                     "-b", "--factory-startup", "--python-exit-code", "1", "--python", script, "--",
                     BlendPath(STAMPED), BlendPath(PLAIN), Path.Combine(m_outDir, "scene.json")
                 })
            startInfo.ArgumentList.Add(argument);

        var (exitCode, output) = await RunBlenderAsync(startInfo);
        Assert.That(exitCode, Is.EqualTo(0), $"The stamped scene was not built:\n{Tail(output)}");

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

    [TestCaseSource(nameof(Cases))]
    public async Task RenderedFileComesFromTheControllerTest(
        string name, RenderEngine engine, RenderFormat format, string shape, string scene, string? pair)
    {
        if (!m_engines.Contains(engine))
            Assert.Ignore($"{engine} is not rendered on this machine ({ENGINES_VARIABLE}).");

        var options = new RenderOptionsData
        {
            Engine = engine,
            Format = format,
            Samples = SAMPLES,
            ResolutionX = SIZE,
            ResolutionY = SIZE
        };

        var blendPath = BlendPath(scene);
        var caseDir = Path.Combine(m_workDir, "out", name);
        Directory.CreateDirectory(caseDir);
        var outputBase = Path.Combine(caseDir, "render_");

        // Multilayer and a forced CPU run the controller's own command line as a process here; the
        // other cases go through BlenderRunner itself, device fallback and output lookup included.
        var onCpu = engine == RenderEngine.Cycles && (m_cyclesOnCpu || shape == MULTILAYER);
        using var timeout = new CancellationTokenSource(BLENDER_TIMEOUT);
        IReadOnlyList<string> rendered;
        try
        {
            rendered = shape == MULTILAYER || onCpu
                ? await RenderCommandLineAsync(blendPath, shape, caseDir, outputBase, options, onCpu ? RenderDevice.CPU : null)
                : await RenderThroughRunnerAsync(blendPath, shape, caseDir, outputBase, options, timeout.Token);
        }
        catch (OperationCanceledException)
        {
            Assert.Fail($"{name}: no render within {BLENDER_TIMEOUT.TotalMinutes:0} minutes.");
            throw;
        }

        var files = new List<string>();
        foreach (var path in rendered)
        {
            Assert.That(File.Exists(path), Is.True, $"{name}: no file at {path}");

            var fileName = rendered.Count == 1
                ? $"{name}{Path.GetExtension(path)}"
                : $"{name}-{files.Count + 1}{Path.GetExtension(path)}";
            File.Copy(path, Path.Combine(m_outDir!, fileName), overwrite: true);
            files.Add(fileName);
        }

        m_cases.Add(new Dictionary<string, object?>
        {
            ["name"] = name,
            ["engine"] = engine.ToString(),
            ["format"] = format.ToString(),
            ["shape"] = shape,
            ["scene"] = scene,
            ["pair"] = pair,
            ["device"] = onCpu ? "CPU" : "as the controller picks",
            ["files"] = files
        });
        WriteManifest();
    }

    #endregion

    #region Cases

    private static IEnumerable<TestCaseData> Cases()
    {
        yield return Case("cycles-still-png", RenderEngine.Cycles, RenderFormat.PNG, STILL, STAMPED, "cycles-still-png-plain");
        yield return Case("cycles-still-png-plain", RenderEngine.Cycles, RenderFormat.PNG, STILL, PLAIN);
        yield return Case("cycles-still-exr", RenderEngine.Cycles, RenderFormat.EXR, STILL, STAMPED);
        yield return Case("cycles-tile-png", RenderEngine.Cycles, RenderFormat.PNG, TILE, STAMPED);
        yield return Case("cycles-batch-png", RenderEngine.Cycles, RenderFormat.PNG, BATCH, STAMPED);
        yield return Case("cycles-batch-exr", RenderEngine.Cycles, RenderFormat.EXR, BATCH, STAMPED);
        yield return Case("cycles-multilayer-exr", RenderEngine.Cycles, RenderFormat.EXR, MULTILAYER, STAMPED);
        yield return Case("eevee-still-png", RenderEngine.Eevee, RenderFormat.PNG, STILL, STAMPED, "eevee-still-png-plain");
        yield return Case("eevee-still-png-plain", RenderEngine.Eevee, RenderFormat.PNG, STILL, PLAIN);
        yield return Case("eevee-still-exr", RenderEngine.Eevee, RenderFormat.EXR, STILL, STAMPED);
        yield return Case("eevee-batch-exr", RenderEngine.Eevee, RenderFormat.EXR, BATCH, STAMPED);
        yield return Case("eevee-multilayer-exr", RenderEngine.Eevee, RenderFormat.EXR, MULTILAYER, STAMPED);
        yield return Case("greasepencil-still-png", RenderEngine.GreasePencil, RenderFormat.PNG, STILL, STAMPED);
    }

    private static TestCaseData Case(
        string name, RenderEngine engine, RenderFormat format, string shape, string scene, string? pair = null)
    {
        return new TestCaseData(name, engine, format, shape, scene, pair);
    }

    #endregion

    #region Tools

    private async Task<IReadOnlyList<string>> RenderThroughRunnerAsync(
        string blendPath, string shape, string caseDir, string outputBase, RenderOptionsData options, CancellationToken token)
    {
        return shape switch
        {
            STILL => [await m_runner.RenderFrameAsync(blendPath, 1, outputBase, options, token)],
            TILE => [await m_runner.RenderFrameAsync(blendPath, 1, outputBase, options, token, TileTask(options))],
            BATCH => (await m_runner.RenderFrameBatchAsync(blendPath, [FrameTask(1, options), FrameTask(2, options)], caseDir, options, token))
                .Select(result => result.RenderedPath)
                .ToList(),
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null)
        };
    }

    /// <summary>
    /// The controller's own command line for the shape, run here as a process: with the device it
    /// forces, and for the multilayer case with <c>-F OPEN_EXR_MULTILAYER</c> in place of its
    /// <c>-F OPEN_EXR</c>.
    /// </summary>
    private async Task<IReadOnlyList<string>> RenderCommandLineAsync(
        string blendPath, string shape, string caseDir, string outputBase, RenderOptionsData options, RenderDevice? device)
    {
        var extension = BlenderRenderArgsBuilder.FormatToExtension(options.Format);
        string args;
        IReadOnlyList<string> expected;
        if (shape == BATCH)
        {
            var batchBase = Path.Combine(caseDir, "f_");
            args = BlenderRunner.BuildFrameRangeArgs(blendPath, 1, 2, batchBase, options, device);
            expected = [$"{batchBase}0001{extension}", $"{batchBase}0002{extension}"];
        }
        else
        {
            args = BlenderRunner.BuildFrameArgs(blendPath, 1, outputBase, options, shape == TILE ? TileTask(options) : null, device);
            expected = [$"{outputBase}0001{extension}"];
        }

        if (shape == MULTILAYER)
        {
            var controllerFormat = $" -F {BlenderRenderArgsBuilder.FormatToBlenderArg(options.Format)} ";
            Assert.That(args, Does.Contain(controllerFormat));
            args = args.Replace(controllerFormat, " -F OPEN_EXR_MULTILAYER ", StringComparison.Ordinal);
        }

        var startInfo = CreateBlenderStartInfo();
        startInfo.Arguments = args;

        var (exitCode, output) = await RunBlenderAsync(startInfo);
        Assert.That(exitCode, Is.EqualTo(0), $"The {shape} render failed:\n{Tail(output)}");

        return expected;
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
            if (line.StartsWith("OUTWIT_RENDER_STAMPS", StringComparison.Ordinal)
                || line.StartsWith("RENDER_METADATA", StringComparison.Ordinal))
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
            ["blendFiles"] = new[] { BlendPath(STAMPED), BlendPath(PLAIN) },
            ["engines"] = m_engines.Select(engine => engine.ToString()).ToArray(),
            ["planned"] = Cases()
                .Where(data => m_engines.Contains((RenderEngine)data.Arguments[1]!))
                .Select(data => (string)data.Arguments[0]!)
                .ToArray(),
            ["cases"] = m_cases
        };

        File.WriteAllText(Path.Combine(m_outDir, "manifest.json"), JsonSerializer.Serialize(manifest, JSON_OPTIONS));
    }

    private string BlendPath(string scene)
    {
        return Path.Combine(m_workDir, $"{scene}.blend");
    }

    private static RenderTaskData TileTask(RenderOptionsData options)
    {
        return new RenderTaskData { Frame = 1, TileMinX = 0f, TileMaxX = 0.5f, Options = options };
    }

    private static RenderTaskData FrameTask(int frame, RenderOptionsData options)
    {
        return new RenderTaskData { Frame = frame, TaskIndex = frame - 1, Options = options };
    }

    private static HashSet<RenderEngine> ParseEngines(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return [RenderEngine.Cycles, RenderEngine.Eevee, RenderEngine.GreasePencil];

        return value
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(name => Enum.Parse<RenderEngine>(name, ignoreCase: true))
            .ToHashSet();
    }

    private static string Tail(string text)
    {
        return text.Length <= 4000 ? text : text[^4000..];
    }

    #endregion
}
