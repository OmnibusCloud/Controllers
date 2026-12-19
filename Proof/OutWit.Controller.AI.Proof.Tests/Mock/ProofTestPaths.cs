using System.Text.RegularExpressions;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Where the tests find what is not in their output folder: the solution, their own project, the
/// model project, and whether they run on the build server.
/// </summary>
internal static class ProofTestPaths
{
    #region Constants

    private const string SOLUTION_FILE = "OutWit.slnx";
    private const string TESTS = "OutWit.Controller.AI.Proof.Tests";
    private const string MODEL = "OutWit.Controller.AI.Proof.Model";
    private const string CI_ENV = "GITHUB_ACTIONS";

    #endregion

    #region Functions

    /// <summary>The solution root above the test output.</summary>
    /// <returns>The folder that holds the solution file.</returns>
    /// <exception cref="InvalidOperationException">The tests do not run under the solution.</exception>
    public static string SolutionRoot()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, SOLUTION_FILE)))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException($"The solution root ({SOLUTION_FILE}) was not found above the test folder.");
    }

    /// <summary>The folder of the test project.</summary>
    /// <returns>The folder.</returns>
    public static string TestsFolder()
    {
        return Path.Combine(SolutionRoot(), "Proof", TESTS);
    }

    /// <summary>The version the model project states.</summary>
    /// <returns>The version.</returns>
    public static string ModelVersion()
    {
        var project = File.ReadAllText(Path.Combine(SolutionRoot(), "Proof", MODEL, MODEL + ".csproj"));
        return Regex.Match(project, "<Version>([^<]+)</Version>").Groups[1].Value;
    }

    #endregion

    #region Properties

    /// <summary>Whether the tests run on the build server, where data a test needs and does not find is a failure and not a skip.</summary>
    public static bool OnBuildServer => string.Equals(Environment.GetEnvironmentVariable(CI_ENV), "true", StringComparison.OrdinalIgnoreCase);

    #endregion
}
