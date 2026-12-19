using System.Globalization;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// Finds what a Linux machine can put around a verification's tree, by trying it: our bubblewrap
/// with the arguments of a real run around a shell that writes its mark, and a systemd scope of the
/// user's with the properties of a real run around a shell that reads the memory cap the kernel holds
/// the scope to. A means that does not do what it must here is not used, and why is said in fixed
/// words (user namespaces refused, as an AppArmor setting of Ubuntu does; no systemd of the user's;
/// the memory controller not given to it). The programs are looked for in the system's own folders,
/// never on a path a user sets. What was found is kept for a while: a machine changes this rarely,
/// and a probe costs two programs started.
/// </summary>
internal static class ProofReplayProbe
{
    #region Constants

    /// <summary>How long what was found is kept.</summary>
    public static readonly TimeSpan KEPT = TimeSpan.FromMinutes(10);

    /// <summary>The cap a probe's scope is given: 64 MiB.</summary>
    public const long PROBE_CAP = 64L << 20;

    /// <summary>Bubblewrap is not on the machine.</summary>
    public const string NO_BWRAP = "bubblewrap is not installed here: the tree of a verification runs under its caps alone";

    /// <summary>Bubblewrap could not make its namespaces.</summary>
    public const string BWRAP_REFUSED = "bubblewrap cannot make the namespaces it needs here (this machine refuses unprivileged user namespaces to it): the tree of a verification runs under its caps alone";

    /// <summary>Bubblewrap did not start a program for another reason.</summary>
    public const string BWRAP_FAILED = "bubblewrap did not start a program here: the tree of a verification runs under its caps alone";

    /// <summary>systemd-run is not on the machine.</summary>
    public const string NO_SYSTEMD = "this machine has no systemd-run: the caps hold the whole tree by a sampled kill";

    /// <summary>The user has no systemd of its own.</summary>
    public const string NO_USER_SYSTEMD = "this user has no systemd of its own to start a scope with: the caps hold the whole tree by a sampled kill";

    /// <summary>The user's systemd does not hold a scope's memory.</summary>
    public const string NO_MEMORY_CONTROLLER = "this user's systemd does not hold the memory of a scope (the memory controller is not given to it): the caps hold the whole tree by a sampled kill";

    /// <summary>A scope did not start for another reason.</summary>
    public const string SCOPE_FAILED = "a systemd scope of this user's did not start here: the caps hold the whole tree by a sampled kill";

    private static readonly string[] BWRAP = ["/usr/bin/bwrap", "/bin/bwrap", "/usr/local/bin/bwrap"];
    private static readonly string[] SYSTEMD_RUN = ["/usr/bin/systemd-run", "/bin/systemd-run"];
    private static readonly TimeSpan PROBE_TIME = TimeSpan.FromSeconds(30);
    private static readonly string[] REFUSALS = ["uid map", "Permission denied", "Operation not permitted", "No permissions", "user namespace"];
    private static readonly string[] NO_BUS = ["Failed to connect", "bus", "No medium found", "XDG_RUNTIME_DIR"];

    #endregion

    #region Fields

    private static readonly object LOCK = new();
    private static (ProofReplayMeans Means, DateTime At)? m_kept;
    private static IReadOnlyList<string> m_heard = [];

    #endregion

    #region Functions

    /// <summary>
    /// What this machine can put around a verification's tree, found now or a while ago.
    /// </summary>
    /// <param name="folder">A folder of the client's where a probe may write and remove its own folder.</param>
    /// <returns>The means.</returns>
    public static ProofReplayMeans Read(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);

        if (OperatingSystem.IsWindows())
            return new ProofReplayMeans { BwrapProblem = ProofReplayMeans.LINUX_ONLY, ScopeProblem = ProofReplayMeans.JOB_OBJECT };

        if (OperatingSystem.IsMacOS())
            return new ProofReplayMeans { BwrapProblem = ProofReplayMeans.LINUX_ONLY, ScopeProblem = ProofReplayMeans.PROCESS_GROUP };

        lock (LOCK)
        {
            if (m_kept is { } kept && DateTime.UtcNow - kept.At < KEPT)
                return kept.Means;

            var means = Probe(folder);
            m_kept = (means, DateTime.UtcNow);
            return means;
        }
    }

    /// <summary>The fixed words of a bubblewrap that did not start, by what it wrote.</summary>
    /// <param name="said">What it wrote on its standard error.</param>
    /// <returns>The words.</returns>
    public static string BwrapWords(string said)
    {
        ArgumentNullException.ThrowIfNull(said);

        return REFUSALS.Any(word => said.Contains(word, StringComparison.OrdinalIgnoreCase)) ? BWRAP_REFUSED : BWRAP_FAILED;
    }

    /// <summary>The fixed words of a scope that did not start, by what <c>systemd-run</c> wrote.</summary>
    /// <param name="said">What it wrote on its standard error.</param>
    /// <returns>The words.</returns>
    public static string ScopeWords(string said)
    {
        ArgumentNullException.ThrowIfNull(said);

        return NO_BUS.Any(word => said.Contains(word, StringComparison.OrdinalIgnoreCase)) ? NO_USER_SYSTEMD : SCOPE_FAILED;
    }

    /// <summary>What the programs of the last probes that failed said, for the node's log: never for a document, since it may name folders.</summary>
    /// <returns>A line a program, the last four.</returns>
    public static IReadOnlyList<string> LastSaid()
    {
        lock (LOCK)
            return m_heard;
    }

    #endregion

    #region Tools

    private static ProofReplayMeans Probe(string folder)
    {
        var own = Path.Combine(folder, "probe-" + Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(8)));
        try
        {
            Directory.CreateDirectory(own);
            var (bwrap, bwrapProblem) = Sandbox(own);
            var (systemdRun, scopeProblem) = Scope(own);
            return new ProofReplayMeans { Bwrap = bwrap, BwrapProblem = bwrapProblem, SystemdRun = systemdRun, ScopeProblem = scopeProblem };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new ProofReplayMeans { BwrapProblem = BWRAP_FAILED, ScopeProblem = SCOPE_FAILED };
        }
        finally
        {
            ProofNodeFolders.Remove(own);
        }
    }

    /// <summary>Bubblewrap with the arguments of a real run around a shell that writes its mark.</summary>
    private static (string Program, string Problem) Sandbox(string folder)
    {
        var program = BWRAP.FirstOrDefault(File.Exists);
        if (program == null)
            return ("", NO_BWRAP);

        var environment = new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" };
        var result = Run(program, ProofReplaySandbox.Arguments(folder, [], environment, ProofReplaySandbox.SHELL, ["-c", "exit 0"]), folder, environment, out _);
        return result.Ending == ProofProcessEnding.Exited && result.ExitCode == 0 && File.Exists(Path.Combine(folder, ProofReplaySandbox.MARK))
            ? (program, "")
            : ("", BwrapWords(Heard("bubblewrap", result)));
    }

    /// <summary>A scope with the properties of a real run around a shell that reads the memory cap the kernel holds it to.</summary>
    private static (string Program, string Problem) Scope(string folder)
    {
        var program = SYSTEMD_RUN.FirstOrDefault(File.Exists);
        if (program == null)
            return ("", NO_SYSTEMD);

        var record = Path.Combine(folder, ProofReplayScope.RECORD);
        var caps = new ProofCapsData { MemoryBytes = PROBE_CAP, WallSeconds = (long)PROBE_TIME.TotalSeconds };
        const string reader = "read -r g < /proc/self/cgroup; read -r m < \"/sys/fs/cgroup${g#0::}/memory.max\"; echo \"$m\"";
        var environment = ProofReplayScope.Environment(new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" });
        var arguments = ProofReplayScope.Arguments(ProofReplayScope.NewUnit(), caps, record, [ProofReplayScope.SHELL, "-c", reader]);
        var result = Run(program, arguments, folder, environment, out var output);
        if (result.Ending != ProofProcessEnding.Exited || result.ExitCode != 0)
            return ("", ScopeWords(Heard("systemd-run", result)));

        var started = File.Exists(record) && ProofProcessMeterScope.Read(File.ReadAllLines(record)).Started;
        if (started && output.LastOrDefault()?.Trim() == PROBE_CAP.ToString(CultureInfo.InvariantCulture))
            return (program, "");

        Heard("the scope's memory cap", result, output.LastOrDefault() ?? "");
        return ("", NO_MEMORY_CONTROLLER);
    }

    /// <summary>Keeps what a probe's program said, for the node's log; it may name the machine's folders, so it never leaves the machine.</summary>
    private static string Heard(string what, ProofProcessResult result, string said = "")
    {
        var text = string.Create(CultureInfo.InvariantCulture, $"{what}: {result.Ending}, exit {result.ExitCode}, signal {result.Signal}: {result.StartError}{result.ErrorTail.Trim()}{said}");
        lock (LOCK)
            m_heard = [.. m_heard.TakeLast(3), text];

        return result.ErrorTail;
    }

    private static ProofProcessResult Run(string program, IReadOnlyList<string> arguments, string folder, IReadOnlyDictionary<string, string> environment, out IReadOnlyList<string> output)
    {
        var lines = new ProofConfirmOutput();
        var result = ProofProcessRunner.Run(new ProofProcessRequest
        {
            Program = program,
            Arguments = arguments,
            Folder = folder,
            Environment = environment,
            WallCap = PROBE_TIME
        }, lines);
        output = lines.Lines;
        return result;
    }

    #endregion
}
