namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The search for the machine's own programs in the folders of its path, in their order. A git is taken when it says its
/// version: a file that does not start, or ends with an error (Apple's, while the licence of Xcode is not agreed to), is none.
/// <para>
/// macOS has a <c>git</c> in <c>/usr/bin</c> whether git is there or not: a stub, which runs the git of Apple's developer
/// tools and, when they are not installed, opens a window that offers to install them and ends with an error. So it is
/// never started before <c>xcode-select</c>, which opens no window, has named a folder of those tools that holds a git.
/// </para>
/// </summary>
internal sealed class ProofProfileProgramSearch
{
    #region Constants

    /// <summary>Apple's stub.</summary>
    public const string APPLE_GIT = "/usr/bin/git";

    /// <summary>What says where Apple's developer tools are.</summary>
    public const string APPLE_SELECT = "/usr/bin/xcode-select";

    private const string VERSION = "git version";

    private const UnixFileMode PROGRAM = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    #endregion

    #region Fields

    private readonly IReadOnlyList<string> m_folders;
    private readonly Func<string, IReadOnlyList<string>, string?> m_ask;
    private readonly string? m_stub;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a search.
    /// </summary>
    /// <param name="folders">The folders, in the order they are looked into.</param>
    /// <param name="ask">Runs a program with arguments: what it said, or null when it did not end well.</param>
    public ProofProfileProgramSearch(IReadOnlyList<string> folders, Func<string, IReadOnlyList<string>, string?> ask)
        : this(folders, ask, OperatingSystem.IsMacOS() ? APPLE_GIT : null)
    {
    }

    /// <summary>
    /// Makes a search on a machine whose stub of git is where it is told.
    /// </summary>
    /// <param name="folders">The folders, in the order they are looked into.</param>
    /// <param name="ask">Runs a program with arguments: what it said, or null when it did not end well.</param>
    /// <param name="stub">The stub's path; null: the machine has none.</param>
    public ProofProfileProgramSearch(IReadOnlyList<string> folders, Func<string, IReadOnlyList<string>, string?> ask, string? stub)
    {
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(ask);

        m_folders = folders;
        m_ask = ask;
        m_stub = stub == null ? null : ProofProfilePaths.Resolve(stub);
    }

    #endregion

    #region Functions

    /// <summary>The folders of this machine's path, and on Windows the system's own behind them.</summary>
    /// <returns>The folders, in their order.</returns>
    public static IReadOnlyList<string> Folders()
    {
        var folders = Folders(Environment.GetEnvironmentVariable("PATH") ?? "");
        return OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("SystemRoot") is { Length: > 0 } system ? [.. folders, Path.Combine(system, "System32")] : folders;
    }

    /// <summary>The folders of a path that are named in full: one that is not would be looked for where the process happens to stand.</summary>
    /// <param name="path">The path, as the system's variable holds it.</param>
    /// <returns>The folders, in their order.</returns>
    internal static IReadOnlyList<string> Folders(string path)
    {
        return
        [
            .. path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(folder => folder.Trim('"')).Where(Path.IsPathFullyQualified)
        ];
    }

    /// <summary>The first git that works.</summary>
    /// <returns>Its path; null when there is none.</returns>
    public string? Git()
    {
        return Places("git").FirstOrDefault(program => !IsEmptyStub(program) && m_ask(program, ["version"])?.StartsWith(VERSION, StringComparison.Ordinal) == true);
    }

    /// <summary>The first curl. It is not asked anything: the tool that runs it judges its version.</summary>
    /// <returns>Its path; null when there is none.</returns>
    public string? Curl()
    {
        return Places("curl").FirstOrDefault();
    }

    #endregion

    #region Tools

    /// <summary>The programs of a name. On Windows an <c>.exe</c> alone: the toolchain's programs start no other by its bare name.</summary>
    private IEnumerable<string> Places(string name)
    {
        return m_folders.Select(folder => Path.Combine(folder, OperatingSystem.IsWindows() ? name + ".exe" : name)).Where(IsProgram);
    }

    private static bool IsProgram(string path)
    {
        try
        {
            return File.Exists(path) && (OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & PROGRAM) != 0);
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            return false;
        }
    }

    /// <summary>Whether a program is Apple's stub, and the developer tools it would run the git of are not there.</summary>
    private bool IsEmptyStub(string program)
    {
        if (m_stub == null || !ProofProfilePaths.Resolve(program).Equals(m_stub, StringComparison.OrdinalIgnoreCase))
            return false;

        var tools = m_ask(APPLE_SELECT, ["-p"])?.Trim();
        return string.IsNullOrEmpty(tools) || !File.Exists(Path.Combine(tools, "usr", "bin", "git"));
    }

    #endregion
}
