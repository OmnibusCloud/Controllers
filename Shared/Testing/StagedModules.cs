using System;
using System.IO;
using System.Linq;

namespace OutWit.Controller.Testing;

/// <summary>
/// The controller modules the build has staged beside the tests. A test that needs one and does not
/// find it fails: skipped, it would leave a green run that has tested nothing.
/// </summary>
internal static class StagedModules
{
    #region Constants

    private const string FOLDER = "@Controllers";

    #endregion

    #region Functions

    /// <summary>The folder of the staged modules, with the modules a test needs in it.</summary>
    /// <param name="modules">The modules' folders, for example <c>grid.module</c>.</param>
    /// <returns>The folder.</returns>
    /// <exception cref="DirectoryNotFoundException">A module is missing: the build did not stage it.</exception>
    public static string PathWith(params string[] modules)
    {
        string path = Path.Combine(AppContext.BaseDirectory, FOLDER);
        string[] missing = modules.Where(module => !Directory.Exists(Path.Combine(path, module))).ToArray();

        if (missing.Length > 0)
            throw new DirectoryNotFoundException($"The build has not staged {string.Join(", ", missing)} under {path}.");

        return path;
    }

    #endregion
}
