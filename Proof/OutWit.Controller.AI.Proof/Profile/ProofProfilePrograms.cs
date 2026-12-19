using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What Mathlib's own tool runs beside the toolchain: <c>git</c>, with which <c>lake</c> fetches the packages a revision
/// names, and <c>curl</c>, which fetches the compiled files. Each is the machine's own, where it has one that works.
/// </summary>
internal sealed class ProofProfilePrograms
{
    #region Constants

    /// <summary>How long a program may take to say what it is.</summary>
    private static readonly TimeSpan ANSWER_CAP = TimeSpan.FromSeconds(30);

    #endregion

    #region Functions

    /// <summary>
    /// Looks for the programs on this machine. Nothing is fetched, and no window is opened for a program that is not there.
    /// </summary>
    /// <param name="folder">A folder of the caller's own, which the programs asked take for their home.</param>
    /// <param name="token">Ends the program that is asked.</param>
    /// <returns>The programs found.</returns>
    /// <exception cref="OperationCanceledException">The search was cancelled.</exception>
    public static ProofProfilePrograms Of(string folder, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(folder);

        var search = new ProofProfileProgramSearch(ProofProfileProgramSearch.Folders(), (program, arguments) => Ask(program, arguments, folder, token));
        return new ProofProfilePrograms { Git = search.Git(), Curl = search.Curl() };
    }

    #endregion

    #region Tools

    /// <summary>What a program says for itself; null when it could not be started or did not end well.</summary>
    private static string? Ask(string program, IReadOnlyList<string> arguments, string folder, CancellationToken token)
    {
        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME"] = folder,
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["PATH"] = Path.GetDirectoryName(program) ?? ""
        };
        if (OperatingSystem.IsWindows())
        {
            environment["USERPROFILE"] = folder;
            if (Environment.GetEnvironmentVariable("SystemRoot") is { Length: > 0 } system)
                environment["SystemRoot"] = system;
        }

        var said = new ProofLeanPreludeLines();
        var process = ProofProcessRunner.Run(new ProofProcessRequest { Program = program, Arguments = arguments, Folder = folder, Environment = environment, WallCap = ANSWER_CAP }, said, token);
        token.ThrowIfCancellationRequested();
        return process.Ending == ProofProcessEnding.Exited && process.ExitCode == 0 ? said.Text : null;
    }

    #endregion

    #region Properties

    /// <summary>The git to run; null when the machine has none that works.</summary>
    public string? Git { get; init; }

    /// <summary>The curl to run; null when the machine has none.</summary>
    public string? Curl { get; init; }

    #endregion
}
