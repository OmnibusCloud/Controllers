using System.Text.RegularExpressions;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;

namespace OutWit.Controller.Render.Tests.Utils;

/// <summary>
/// Every Blender command line the controller builds switches off the Python a scene carries
/// (<c>--disable-autoexec</c>), before the scene it opens. What Blender makes of it, with a user's
/// preferences that allow scripts, is held by <see cref="BlenderRunnerAutoexecTests"/> in the
/// render-metadata workflow.
/// </summary>
[TestFixture]
public sealed class BlenderCommandLineAutoexecTests
{
    #region Constants

    private const string CONTROLLER_SOURCES_SUBPATH = "Render/OutWit.Controller.Render";

    private const string BUILDER_FILE = "BlenderRenderArgsBuilder.cs";

    /// <summary>A Blender background switch written as a C# string: a command line built by hand.</summary>
    private static readonly Regex BACKGROUND_LITERAL = new(@"""(-b|--background)(\s|"")", RegexOptions.Compiled);

    #endregion

    #region Builder Tests

    [Test]
    public void BackgroundArgsDisableAutoexecBeforeTheSceneTest()
    {
        Assert.That(BlenderRenderArgsBuilder.BuildBackgroundArgs(), Is.EqualTo("-b --disable-autoexec"));
        Assert.That(BlenderRenderArgsBuilder.BuildBackgroundArgs(null), Is.EqualTo("-b --disable-autoexec"));
        Assert.That(BlenderRenderArgsBuilder.BuildBackgroundArgs("/work/scene.blend"), Is.EqualTo("-b --disable-autoexec \"/work/scene.blend\""));
    }

    [Test]
    public void SingleFrameCommandLineDisablesAutoexecTest()
    {
        var args = BlenderRunner.BuildFrameArgs("/work/scene.blend", 3, "/work/out_", new RenderOptionsData(), null, null);

        Assert.That(args, Does.StartWith("-b --disable-autoexec \"/work/scene.blend\" "));
    }

    [Test]
    public void TiledFrameCommandLineDisablesAutoexecTest()
    {
        var options = new RenderOptionsData();
        var tile = new RenderTaskData { Frame = 1, TileMinX = 0f, TileMaxX = 0.5f, Options = options };

        var args = BlenderRunner.BuildFrameArgs("/work/scene.blend", 1, "/work/out_", options, tile, RenderDevice.CPU);

        Assert.That(args, Does.StartWith("-b --disable-autoexec \"/work/scene.blend\" "));
    }

    [TestCase(RenderEngine.Cycles)]
    [TestCase(RenderEngine.Eevee)]
    [TestCase(RenderEngine.GreasePencil)]
    public void PersistentBatchCommandLineDisablesAutoexecTest(RenderEngine engine)
    {
        var args = BlenderRunner.BuildFrameRangeArgs("/work/scene.blend", 1, 8, "/work/f_", new RenderOptionsData { Engine = engine }, null);

        Assert.That(args, Does.StartWith("-b --disable-autoexec \"/work/scene.blend\" "));
    }

    #endregion

    #region Source Tests

    [Test]
    public void EveryBlenderCommandLineStartsWithTheBackgroundBuilderTest()
    {
        // The version, resolution, validation, bake, benchmark and device probes build their command
        // lines inline: none may write Blender's background switch by hand, so none can leave out
        // --disable-autoexec.
        var solutionRoot = RenderTestAssetPaths.FindSolutionRoot();
        Assert.That(solutionRoot, Is.Not.Null, "The solution root was not found.");

        var sources = Path.Combine(solutionRoot!, CONTROLLER_SOURCES_SUBPATH.Replace('/', Path.DirectorySeparatorChar));
        var files = Directory.EnumerateFiles(sources, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                           && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToList();
        Assert.That(files, Has.Some.EndsWith("BlenderRunner.cs"), "The controller's sources were not found.");

        var offenders = new List<string>();
        foreach (var file in files.Where(path => Path.GetFileName(path) != BUILDER_FILE))
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (BACKGROUND_LITERAL.IsMatch(lines[i]))
                    offenders.Add($"{Path.GetFileName(file)}:{i + 1}: {lines[i].Trim()}");
            }
        }

        Assert.That(offenders, Is.Empty,
            "A Blender command line is written by hand: start it with BlenderRenderArgsBuilder.BuildBackgroundArgs, which disables autoexec.");

        var callers = files.Count(path => File.ReadAllText(path).Contains("BlenderRenderArgsBuilder.BuildBackgroundArgs(", StringComparison.Ordinal));
        Assert.That(callers, Is.GreaterThanOrEqualTo(2), "BlenderRunner and the attachment remap build their command lines with the builder.");
    }

    #endregion
}
