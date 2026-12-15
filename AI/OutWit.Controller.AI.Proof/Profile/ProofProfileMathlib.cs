using System.Globalization;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Mathlib's own tool at a revision, as a node runs it to make the revision's replay profile: the revision fetched
/// alone by git (one commit, no history), its <c>lean-toolchain</c> held to the release, and Mathlib's cache tool,
/// which the revision's own <c>lake</c> builds from the revision's sources, asked for the revision's compiled files
/// (<c>lake exe cache get-</c>: fetched, not unpacked). It is the revision's own code, which runs on trusted machines
/// only; its home, its caches and its temporary folder are the job's own folder, since an older tool writes under the
/// home folder whatever its settings say. Its environment holds nothing of the machine's but the folders of
/// <c>git</c> and <c>curl</c>, which it runs, and on Windows the system's folder.
/// </summary>
internal static class ProofProfileMathlib
{
    #region Constants

    /// <summary>Mathlib's repository.</summary>
    public const string REPOSITORY = "https://github.com/leanprover-community/mathlib4";

    /// <summary>The wall-clock cap of a program: the cache tool's build and the fetch of half a gigabyte.</summary>
    public static readonly TimeSpan WALL_CAP = TimeSpan.FromMinutes(60);

    /// <summary>The memory cap of a program's tree: the cache tool's build.</summary>
    public const long MEMORY_CAP = 8L << 30;

    /// <summary>The folder of the revision's checkout, in the job's folder.</summary>
    public const string CHECKOUT = "mathlib";

    /// <summary>The folder the cache tool keeps the packed files in, in the job's folder.</summary>
    public const string CACHE = "cache";

    /// <summary>
    /// The longest path below the job's folder that the tool's run needs: a pack of one of the packages <c>lake</c>
    /// fetches with <c>git</c> (<c>mathlib/.lake/packages/LeanSearchClient/.git/objects/pack/</c>), which takes no long
    /// paths on Windows either; the same for the revisions of Lean 4.35.0, 4.36.0-rc1 and 4.36.0.
    /// </summary>
    public const int LONGEST = 113;

    private const string HOME = "home";
    private const string TEMPORARY = "temp";
    private const int SAID = 1024;

    #endregion

    #region Functions

    /// <summary>
    /// Fetches the revision and runs its cache tool.
    /// </summary>
    /// <param name="toolchain">The revision's toolchain.</param>
    /// <param name="folder">The job's folder.</param>
    /// <param name="version">The revision's Lean version, which its <c>lean-toolchain</c> must name.</param>
    /// <param name="commit">Mathlib's full commit.</param>
    /// <param name="steps">Hears each step's name, seconds and peak.</param>
    /// <param name="token">Ends every program.</param>
    /// <returns>The folders the packed files may be in, the one the tool was told first.</returns>
    /// <exception cref="ProofProfileException">A program failed, or the revision is not of the release.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static IReadOnlyList<string> Run(ProofLeanSetup toolchain, string folder, string version, string commit, Action<string, ProofProcessResult> steps, CancellationToken token)
    {
        var checkout = Path.Combine(folder, CHECKOUT);
        Directory.CreateDirectory(checkout);
        foreach (var name in new[] { HOME, TEMPORARY, CACHE })
            Directory.CreateDirectory(Path.Combine(folder, name));

        var environment = Environment(toolchain, folder);
        var git = Which("git") ?? throw new ProofProfileException(ProofProfileFault.Program, "git is not on this machine: a profile is made with Mathlib's own tool, which needs it");
        string[][] fetch = [["init", "-q"], ["remote", "add", "origin", REPOSITORY], ["fetch", "-q", "--depth", "1", "origin", commit], ["checkout", "-q", "FETCH_HEAD"]];
        foreach (var arguments in fetch)
            Run(git, arguments, checkout, environment, "git " + arguments[0], steps, token);

        var lines = new ProofLeanPreludeLines();
        Run(git, ["rev-parse", "HEAD"], checkout, environment, "git rev-parse", steps, token, lines);
        if (!lines.Text.Trim().Equals(commit, StringComparison.Ordinal))
            throw new ProofProfileException(ProofProfileFault.Contents, "the revision fetched is not the one asked for");

        var named = File.ReadAllText(Path.Combine(checkout, "lean-toolchain")).Trim();
        if (!named.Equals("leanprover/lean4:v" + version, StringComparison.Ordinal))
            throw new ProofProfileException(ProofProfileFault.Contents, $"Mathlib at the revision is made for another Lean than {version}");

        // The tool's own words for "fetch, and unpack nothing"; a tool that does not know them fetches and unpacks.
        var lake = Path.Combine(toolchain.Bin, OperatingSystem.IsWindows() ? "lake.exe" : "lake");
        if (!TryRun(lake, ["exe", "cache", "get-"], checkout, environment, "cache get-", steps, token))
            Run(lake, ["exe", "cache", "get"], checkout, environment, "cache get", steps, token);

        return [Path.Combine(folder, CACHE), Path.Combine(folder, HOME, ".cache", "mathlib"), Path.Combine(folder, HOME, ".cache", "mathlib", "f")];
    }

    #endregion

    #region Tools

    private static void Run(string program, IReadOnlyList<string> arguments, string folder, IReadOnlyDictionary<string, string> environment, string step,
        Action<string, ProofProcessResult> steps, CancellationToken token, ProofLeanPreludeLines? lines = null)
    {
        var said = lines ?? new ProofLeanPreludeLines();
        var process = Start(program, arguments, folder, environment, said, token);
        steps(step, process);
        token.ThrowIfCancellationRequested();
        if (process.Ending != ProofProcessEnding.Exited || process.ExitCode != 0)
            throw new ProofProfileException(ProofProfileFault.Program, $"{step} ended {Ending(process)}: {Fit(said.Text + process.ErrorTail, folder)}");
    }

    private static bool TryRun(string program, IReadOnlyList<string> arguments, string folder, IReadOnlyDictionary<string, string> environment, string step,
        Action<string, ProofProcessResult> steps, CancellationToken token)
    {
        var process = Start(program, arguments, folder, environment, new ProofLeanPreludeLines(), token);
        steps(step, process);
        token.ThrowIfCancellationRequested();
        return process.Ending == ProofProcessEnding.Exited && process.ExitCode == 0;
    }

    private static ProofProcessResult Start(string program, IReadOnlyList<string> arguments, string folder, IReadOnlyDictionary<string, string> environment, IProofProcessSink sink,
        CancellationToken token)
    {
        return ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = program, Arguments = arguments, Folder = folder, Environment = environment, WallCap = WALL_CAP, MemoryCap = MEMORY_CAP,
            ErrorTail = ProofCompiledReplay.ERROR_TAIL
        }, sink, token);
    }

    /// <summary>The tool's environment: the toolchain's and the job's folders, and the folders of <c>git</c> and <c>curl</c>.</summary>
    private static IReadOnlyDictionary<string, string> Environment(ProofLeanSetup toolchain, string folder)
    {
        var home = Path.Combine(folder, HOME);
        var temporary = Path.Combine(folder, TEMPORARY);
        var path = new List<string> { toolchain.Bin };
        foreach (var program in new[] { "git", "curl" })
        {
            if (Which(program) is { } found && !path.Contains(Path.GetDirectoryName(found)!))
                path.Add(Path.GetDirectoryName(found)!);
        }

        var variables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME"] = home,
            ["XDG_CACHE_HOME"] = Path.Combine(home, ".cache"),
            ["MATHLIB_CACHE_DIR"] = Path.Combine(folder, CACHE),
            ["GIT_TERMINAL_PROMPT"] = "0",
            ["LEAN_ABORT_ON_PANIC"] = "1"
        };

        if (OperatingSystem.IsWindows())
        {
            variables["USERPROFILE"] = home;
            variables["TEMP"] = temporary;
            variables["TMP"] = temporary;
            if (System.Environment.GetEnvironmentVariable("SystemRoot") is { Length: > 0 } system)
            {
                variables["SystemRoot"] = system;
                path.Add(Path.Combine(system, "System32"));
            }
        }
        else
        {
            variables["TMPDIR"] = temporary;
        }

        variables["PATH"] = string.Join(Path.PathSeparator, path);
        return variables;
    }

    /// <summary>A program on the machine's path, by its name; null when there is none.</summary>
    private static string? Which(string program)
    {
        var names = OperatingSystem.IsWindows() ? new[] { program + ".exe", program + ".cmd" } : [program];
        foreach (var folder in (System.Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var name in names)
            {
                var path = Path.Combine(folder, name);
                if (File.Exists(path))
                    return path;
            }
        }

        return null;
    }

    private static string Ending(ProofProcessResult process)
    {
        return process.Ending switch
        {
            ProofProcessEnding.Exited => string.Create(CultureInfo.InvariantCulture, $"with {process.ExitCode}"),
            ProofProcessEnding.Signaled => string.Create(CultureInfo.InvariantCulture, $"by the signal {process.Signal}"),
            ProofProcessEnding.TimedOut => "past its wall-clock cap",
            ProofProcessEnding.MemoryCapped => "past its memory cap",
            ProofProcessEnding.NotStarted => "before it started: " + process.StartError,
            _ => "cancelled"
        };
    }

    private static string Fit(string said, string folder)
    {
        var text = said.Trim();
        var end = text.Length > 8 * SAID ? text[^(8 * SAID)..] : text;
        var fit = ProofCheckMessages.Normalise(end, ProofCheckRoots.Of(folder, [], "", [folder]), 8 * SAID).ReplaceLineEndings(" ");
        return fit.Length <= SAID ? fit : fit[^SAID..];
    }

    #endregion
}
