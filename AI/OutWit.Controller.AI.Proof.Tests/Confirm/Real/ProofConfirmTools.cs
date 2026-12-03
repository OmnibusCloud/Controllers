using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Confirm.Real;

/// <summary>
/// The folders of <c>which</c>, <c>git</c> and <c>env</c> on the build server's runner, which the
/// toolchain's comparator asks for before it judges two exports (it runs none of them then): on
/// Linux the system's, on Windows Git for Windows' (its <c>usr\bin</c> holds <c>which</c> and
/// <c>env</c>, its <c>cmd</c> holds <c>git</c>), else wherever the runner's path finds them.
/// </summary>
internal static class ProofConfirmTools
{
    #region Constants

    private const string PATH = "PATH";
    private const string PROGRAM_FILES = "ProgramFiles";

    #endregion

    #region Functions

    /// <summary>
    /// The folders, each once, in the order the programs were found. Ignores the calling test when
    /// one is missing (fails it on the build server).
    /// </summary>
    /// <returns>The folders.</returns>
    public static IReadOnlyList<string> Require()
    {
        var windows = OperatingSystem.IsWindows();
        var names = windows ? new[] { "which.exe", "git.exe", "env.exe" } : ["which", "git", "env"];
        var candidates = new List<string>();
        if (windows && Environment.GetEnvironmentVariable(PROGRAM_FILES) is { Length: > 0 } programs)
            candidates.AddRange([Path.Combine(programs, "Git", "usr", "bin"), Path.Combine(programs, "Git", "cmd")]);

        candidates.AddRange((Environment.GetEnvironmentVariable(PATH) ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Select(folder => folder.Trim('"')));

        var folders = new List<string>();
        var missing = new List<string>();
        foreach (var name in names)
        {
            var folder = candidates.FirstOrDefault(candidate => File.Exists(Path.Combine(candidate, name)));
            if (folder == null)
                missing.Add(name);
            else if (!folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
                folders.Add(folder);
        }

        if (missing.Count > 0)
        {
            var message = $"The comparator asks for {string.Join(", ", missing)}, which this machine's path does not hold.";
            if (ProofTestPaths.OnBuildServer)
                Assert.Fail(message);

            Assert.Ignore(message);
        }

        return folders;
    }

    #endregion
}
