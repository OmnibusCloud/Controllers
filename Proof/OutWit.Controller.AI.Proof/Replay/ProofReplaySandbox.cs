namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// Our bubblewrap around the whole tree of a verification (Linux): every namespace unshared (no
/// network, no other process, no host name), the tree ended with its parent, a session of its own,
/// a cleared environment with only the variables the program is given; the system's programs and
/// libraries (<c>/usr</c>, the system folders that lead into it, <c>/etc/ld.so.cache</c> and
/// <c>/etc/alternatives</c>) and the toolchain read-only; the job's folder writable; a private
/// <c>/proc</c>, <c>/dev</c> and <c>/tmp</c>; nothing of <c>/run</c>, of the home folder, or of any
/// other folder of the machine. The program is started through a shell inside that first writes a
/// mark into the job's folder: a run whose mark is missing never started inside the sandbox.
/// </summary>
internal static class ProofReplaySandbox
{
    #region Constants

    /// <summary>The mark the sandbox's first process writes into the job's folder.</summary>
    public const string MARK = ".sandbox-started";

    /// <summary>The shell inside the sandbox.</summary>
    public const string SHELL = "/bin/sh";

    /// <summary>What the shell runs: the mark, then the program in its own place.</summary>
    public const string STARTER = "echo started > \"$0\"; exec \"$@\"";

    /// <summary>The system's folders that lead into <c>/usr</c> or hold its libraries beside it.</summary>
    private static readonly string[] SYSTEM_FOLDERS = ["/bin", "/sbin", "/lib", "/lib32", "/lib64", "/libx32"];

    /// <summary>The system's files the loader and the program's <c>which</c> need.</summary>
    private static readonly string[] SYSTEM_FILES = ["/etc/ld.so.cache", "/etc/alternatives"];

    #endregion

    #region Functions

    /// <summary>
    /// The arguments of <c>bwrap</c> that run a program in the sandbox.
    /// </summary>
    /// <param name="folder">The job's folder, by its full path: writable, the program's working folder, where the mark is written.</param>
    /// <param name="readOnly">The folders the program reads, by their full paths: the toolchain and the controller's own programs.</param>
    /// <param name="environment">The whole environment of the program.</param>
    /// <param name="program">The program, by its full path.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <param name="link">What a system folder is a link to; null when it is none. Null: the machine's.</param>
    /// <param name="exists">Whether a path exists. Null: the machine's.</param>
    /// <returns>The arguments.</returns>
    public static List<string> Arguments(string folder, IReadOnlyList<string> readOnly, IReadOnlyDictionary<string, string> environment, string program,
        IReadOnlyList<string> arguments, Func<string, string?>? link = null, Func<string, bool>? exists = null)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(readOnly);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(arguments);

        link ??= Link;
        exists ??= path => Directory.Exists(path) || File.Exists(path);

        var list = new List<string> { "--unshare-all", "--die-with-parent", "--new-session", "--clearenv", "--ro-bind", "/usr", "/usr" };
        foreach (var system in SYSTEM_FOLDERS)
        {
            if (link(system) is { } target)
                list.AddRange(["--symlink", target, system]);
            else if (exists(system))
                list.AddRange(["--ro-bind", system, system]);
        }

        foreach (var file in SYSTEM_FILES.Where(exists))
            list.AddRange(["--ro-bind", file, file]);

        list.AddRange(["--proc", "/proc", "--dev", "/dev", "--tmpfs", "/tmp"]);
        foreach (var path in readOnly.Distinct(StringComparer.Ordinal))
            list.AddRange(["--ro-bind", path, path]);

        list.AddRange(["--bind", folder, folder]);
        foreach (var (name, value) in environment.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            list.AddRange(["--setenv", name, value]);

        list.AddRange(["--chdir", folder, "--", SHELL, "-c", STARTER, MarkOf(folder), program, .. arguments]);
        return list;
    }

    /// <summary>The mark the sandbox's first process writes into the job's folder.</summary>
    /// <param name="folder">The job's folder, by its full path.</param>
    /// <returns>The mark's path, as the sandbox sees it and the node does.</returns>
    public static string MarkOf(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        return folder.TrimEnd('/') + "/" + MARK;
    }

    #endregion

    #region Tools

    /// <summary>What a path is a link to, as the link writes it; null when it is no link.</summary>
    private static string? Link(string path)
    {
        try
        {
            return new FileInfo(path).LinkTarget ?? new DirectoryInfo(path).LinkTarget;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    #endregion
}
