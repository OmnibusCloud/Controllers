using System.Reflection;

namespace OutWit.Controller.AI.Vision.Live.KitTests.Mock;

/// <summary>Where the kit's rig finds the repository's files and the staged modules.</summary>
internal static class VisionKitPaths
{
    #region Constants

    /// <summary>The kit's folder.</summary>
    public const string KIT = "Vision/OutWit.Controller.AI.Vision.Live/kit/objects-on-plane";

    /// <summary>The controller's bundled scripts.</summary>
    public const string SCRIPTS = "Vision/OutWit.Controller.AI.Vision/Scripts";

    /// <summary>The modules a run needs, on the host and on the nodes alike.</summary>
    public static readonly IReadOnlyList<string> MODULES = ["vision.module", "variables.module", "grid.module", "render.module"];

    #endregion

    #region Functions

    /// <summary>The repository's root: the folder that holds OutWit.slnx above the tests.</summary>
    /// <returns>The folder.</returns>
    public static string SolutionRoot()
    {
        var directory = TestContext.CurrentContext.TestDirectory;
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory, "OutWit.slnx")))
                return directory;

            directory = Path.GetDirectoryName(directory);
        }

        throw new DirectoryNotFoundException("OutWit.slnx was not found above the tests");
    }

    /// <summary>A file of the repository by its path from the root.</summary>
    /// <param name="relative">The path, with forward slashes.</param>
    /// <returns>The full path.</returns>
    public static string Of(string relative)
    {
        return Path.Combine(SolutionRoot(), relative.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>
    /// Lays out the rig's one folder of modules, taken from the build's staged folder: exactly the four a run needs.
    /// </summary>
    /// <param name="root">The rig's folder.</param>
    /// <returns>The folder of modules.</returns>
    public static string Stage(string root)
    {
        var staged = Path.Combine(SolutionRoot(), "@Controllers", Configuration);
        var modules = Path.Combine(root, "modules");
        foreach (var module in MODULES)
        {
            var source = Path.Combine(staged, module);
            if (!File.Exists(Path.Combine(source, "controller.json")))
                Assert.Fail($"the build staged no {module} under @Controllers/{Configuration}");

            foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(modules, module, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, overwrite: true);
            }
        }

        return modules;
    }

    #endregion

    #region Properties

    /// <summary>The configuration this assembly was built with.</summary>
    public static string Configuration =>
        typeof(VisionKitPaths).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "Debug";

    #endregion
}
