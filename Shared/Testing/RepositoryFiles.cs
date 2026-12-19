using System;
using System.IO;

namespace OutWit.Controller.Testing;

/// <summary>
/// The files of the repository a test holds the code to: a README, a script, a baseline.
/// </summary>
internal static class RepositoryFiles
{
    #region Constants

    private const string SOLUTION = "OutWit.slnx";

    #endregion

    #region Functions

    /// <summary>The full path of a file of the repository.</summary>
    /// <param name="path">The parts of its path from the repository's root.</param>
    /// <returns>The full path.</returns>
    public static string PathOf(params string[] path)
    {
        return Path.Combine(Root(), Path.Combine(path));
    }

    /// <summary>The repository's root: the folder above the test binaries that holds the solution.</summary>
    /// <returns>The folder.</returns>
    private static string Root()
    {
        for (string? folder = AppContext.BaseDirectory; folder != null; folder = Path.GetDirectoryName(folder))
        {
            if (File.Exists(Path.Combine(folder, SOLUTION)))
                return folder;
        }

        throw new DirectoryNotFoundException($"No folder above {AppContext.BaseDirectory} holds {SOLUTION}.");
    }

    #endregion
}
