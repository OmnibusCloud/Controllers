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
/// <c>git</c> and <c>curl</c>, which it runs, and on Windows the system's folder. Git reads no settings of the machine's
/// nor of its user's, whichever git it is, but the job's own (<see cref="SETTINGS"/>): the checkout has the same bytes on
/// every machine, and nothing of a person's (a proxy, a helper that asks for a password) has a part in it.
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
    /// paths on Windows either; the same for the revisions of Lean 4.35.0, 4.36.0-rc1 and 4.36.0. What git would write
    /// beside the packs on its own time has longer names, and <see cref="SETTINGS"/> keeps it from that.
    /// </summary>
    public const int LONGEST = 113;

    /// <summary>
    /// The disk the tool's run takes below the job's folder, at the most: the checkout, the packages <c>lake</c> fetches, the
    /// tool's own build and the revision's packed files, 0.8 GB together for a revision of Lean 4.36.0-rc1.
    /// </summary>
    public const long DISK = 1L << 30;

    /// <summary>
    /// Git's settings for the job: no maintenance of what it fetched, which it would begin by itself behind a fetch, in
    /// programs that outlive it. The checkouts are read once and removed.
    /// </summary>
    public const string SETTINGS = "[gc]\n\tauto = 0\n[maintenance]\n\tauto = false\n[fetch]\n\twriteCommitGraph = false\n";

    private const string HOME = "home";
    private const string TEMPORARY = "temp";
    private const string GIT_SETTINGS = ".gitconfig";
    private const int SAID = 1024;

    #endregion

    #region Functions

    /// <summary>
    /// Fetches the revision and runs its cache tool.
    /// </summary>
    /// <param name="toolchain">The revision's toolchain.</param>
    /// <param name="programs">The git and the curl the tool runs.</param>
    /// <param name="folder">The job's folder.</param>
    /// <param name="version">The revision's Lean version, which its <c>lean-toolchain</c> must name.</param>
    /// <param name="commit">Mathlib's full commit.</param>
    /// <param name="steps">Hears each step's name, seconds and peak.</param>
    /// <param name="token">Ends every program.</param>
    /// <returns>The folders the packed files may be in, the one the tool was told first.</returns>
    /// <exception cref="ProofProfileException">A program failed, the disk is full, or the revision is not of the release.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static IReadOnlyList<string> Run(ProofLeanSetup toolchain, ProofProfilePrograms programs, string folder, string version, string commit, Action<string, ProofProcessResult> steps,
        CancellationToken token)
    {
        var git = programs.Git ?? throw new InvalidOperationException("The tool is run with a git.");
        var checkout = Path.Combine(folder, CHECKOUT);
        Directory.CreateDirectory(checkout);
        foreach (var name in new[] { HOME, TEMPORARY, CACHE })
            Directory.CreateDirectory(Path.Combine(folder, name));

        File.WriteAllText(Path.Combine(folder, HOME, GIT_SETTINGS), SETTINGS);
        var environment = Environment(toolchain, programs, folder);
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

    /// <summary>
    /// The tool's environment: the toolchain's folder and those of <c>git</c> and <c>curl</c> on its path, so that
    /// <c>lake</c> and the cache tool, which start the two by their bare names, find the ones given; the job's folders;
    /// and no settings of git's but the job's.
    /// </summary>
    /// <param name="toolchain">The revision's toolchain.</param>
    /// <param name="programs">The git and the curl the tool runs.</param>
    /// <param name="folder">The job's folder.</param>
    /// <returns>The variables, and nothing else.</returns>
    internal static IReadOnlyDictionary<string, string> Environment(ProofLeanSetup toolchain, ProofProfilePrograms programs, string folder)
    {
        var home = Path.Combine(folder, HOME);
        var temporary = Path.Combine(folder, TEMPORARY);
        var path = new List<string> { toolchain.Bin };
        foreach (var program in new[] { programs.Git, programs.Curl })
        {
            if (Path.GetDirectoryName(program) is { Length: > 0 } place && !path.Contains(place))
                path.Add(place);
        }

        var variables = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["HOME"] = home,
            ["XDG_CACHE_HOME"] = Path.Combine(home, ".cache"),
            ["MATHLIB_CACHE_DIR"] = Path.Combine(folder, CACHE),
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["GIT_CONFIG_GLOBAL"] = Path.Combine(home, GIT_SETTINGS),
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

    /// <summary>
    /// The failure of a program of the tool: the disk's when it said that the volume is full, or when the volume is
    /// (<c>curl</c> says of a file it cannot write that it cannot write it, and no more); the program's own otherwise.
    /// </summary>
    /// <param name="step">The program, in words.</param>
    /// <param name="process">How it ended.</param>
    /// <param name="said">What it wrote to its standard output.</param>
    /// <param name="folder">The job's folder, which the sentence does not name.</param>
    /// <param name="free">The free bytes of the folder's volume now; below 0 when the system does not say.</param>
    /// <returns>The exception, to be thrown.</returns>
    internal static ProofProfileException Failure(string step, ProofProcessResult process, string said, string folder, long free)
    {
        var words = said + process.ErrorTail;
        var full = ProofProfileDisk.IsFull(words) || free is >= 0 and < ProofProfileDisk.SPENT;
        return new ProofProfileException(full ? ProofProfileFault.Disk : ProofProfileFault.Program, $"{step} ended {Ending(process)}: {Fit(words, folder)}");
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
            throw Failure(step, process, said.Text, folder, ProofProfileDisk.Free(folder));
    }

    /// <summary>Runs a program that may fail, and be followed by another; a full disk is no failure another one helps.</summary>
    private static bool TryRun(string program, IReadOnlyList<string> arguments, string folder, IReadOnlyDictionary<string, string> environment, string step,
        Action<string, ProofProcessResult> steps, CancellationToken token)
    {
        var said = new ProofLeanPreludeLines();
        var process = Start(program, arguments, folder, environment, said, token);
        steps(step, process);
        token.ThrowIfCancellationRequested();
        if (process.Ending == ProofProcessEnding.Exited && process.ExitCode == 0)
            return true;

        var failure = Failure(step, process, said.Text, folder, ProofProfileDisk.Free(folder));
        return failure.Fault == ProofProfileFault.Disk ? throw failure : false;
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
