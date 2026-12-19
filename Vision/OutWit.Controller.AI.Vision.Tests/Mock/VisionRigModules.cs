using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Security.Cryptography;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// The controller modules the engine rig loads, laid out in folders of the rig's own. Every controller of the
/// repository stages its module into one folder (<c>@Controllers/&lt;configuration&gt;</c> at the solution root); the
/// host takes from it exactly the modules a run needs (Vision, Variables, Grid and Render), the Vision module held to
/// be the controller this build made. The nodes take Variables and, as their Render, the rig's stand-in
/// (<see cref="VisionRenderNodeModule"/>): this test assembly in a module folder of its own, which the engine's plugin
/// loader takes from the assemblies the process already holds.
/// </summary>
internal static class VisionRigModules
{
    #region Constants

    /// <summary>The Vision controller's module.</summary>
    public const string VISION = "vision.module";

    /// <summary>The module Vision and Render depend on.</summary>
    public const string VARIABLES = "variables.module";

    /// <summary>The module of Grid.ForEach and Grid.Replicas.</summary>
    public const string GRID = "grid.module";

    /// <summary>The Render controller's module, whose host activities the scripts call.</summary>
    public const string RENDER = "render.module";

    /// <summary>The modules of the rig's host.</summary>
    public static readonly IReadOnlyList<string> HOST = [VISION, VARIABLES, GRID, RENDER];

    private const string MANIFEST = "controller.json";
    private const string VISION_ASSEMBLY = "OutWit.Controller.AI.Vision.dll";
    private const string RIG_FOLDER = "@Rig";
    private const string STAGED_FOLDER = "@Controllers";

    #endregion

    #region Functions

    /// <summary>Lays out the host's and the nodes' folders of a fixture. Ignores the test locally when the build staged no module; fails it on the build server.</summary>
    /// <param name="name">The fixture's name; an earlier folder of that name is replaced.</param>
    /// <returns>The host's folder and the nodes' folder.</returns>
    public static (string Host, string Node) Stage(string name)
    {
        var staged = Path.Combine(VisionTestPaths.SolutionRoot(), STAGED_FOLDER, Configuration);
        var missing = HOST.Where(module => !File.Exists(Path.Combine(staged, module, MANIFEST))).ToList();
        if (missing.Count > 0)
            Missing($"the build staged no {string.Join(", ", missing)} under '{staged}'");

        var built = Path.Combine(TestContext.CurrentContext.TestDirectory, VISION_ASSEMBLY);
        if (!string.Equals(Sha256(Path.Combine(staged, VISION, VISION_ASSEMBLY)), Sha256(built), StringComparison.Ordinal))
            Assert.Fail($"the staged {VISION} is not the controller the tests run against: build the test project again");

        var root = Path.Combine(TestContext.CurrentContext.TestDirectory, RIG_FOLDER, name);
        TryDelete(root);

        var host = Path.Combine(root, "host");
        foreach (var module in HOST)
            Copy(Path.Combine(staged, module), Path.Combine(host, module));

        var node = Path.Combine(root, "node");
        Copy(Path.Combine(staged, VARIABLES), Path.Combine(node, VARIABLES));
        var standIn = Path.Combine(node, RENDER);
        Directory.CreateDirectory(standIn);
        var tests = typeof(VisionRigModules).Assembly.Location;
        File.Copy(tests, Path.Combine(standIn, Path.GetFileName(tests)), overwrite: true);

        return (host, node);
    }

    /// <summary>
    /// Ends a fixture or a test for a prerequisite it does not have: skipped on a developer's machine, a failure on the
    /// build server, where its absence would hide every test behind it.
    /// </summary>
    /// <param name="reason">What is missing.</param>
    [DoesNotReturn]
    public static void Missing(string reason)
    {
        if (string.Equals(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"), "true", StringComparison.OrdinalIgnoreCase))
            Assert.Fail(reason);

        Assert.Ignore(reason);
        throw new InvalidOperationException(reason);
    }

    /// <summary>Removes a folder of a rig; best-effort (a library loaded from it stays mapped while the process lives).</summary>
    /// <param name="folder">The folder.</param>
    public static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // overwritten by the next rig of that name
        }
    }

    #endregion

    #region Tools

    private static void Copy(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    private static string Sha256(string path)
    {
        if (!File.Exists(path))
            return "";

        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    #endregion

    #region Properties

    /// <summary>The configuration this test assembly was built with (Release on the build server).</summary>
    public static string Configuration =>
        typeof(VisionRigModules).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "Debug";

    #endregion
}
