using System.Globalization;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// A systemd scope of the node's user around the whole tree of a verification (Linux): the kernel
/// holds the memory of every process in it to the cap (<c>MemoryMax</c>, with no swap past it), and
/// systemd ends the scope past the wall cap and a minute (<c>RuntimeMaxSec</c>; the node's own wall
/// cap acts first, so that its record decides). The scope's first process is a shell of ours that
/// stays in it while the program runs: it writes into the job's folder that it ran, runs the program,
/// and before it ends writes the kernel's count of the processes ended at the cap, while the scope
/// and its counts are still there (<see cref="ProofProcessMeterScope"/>). A process the kernel ends
/// at the cap does not end the rest (<c>OOMPolicy=continue</c>), so the shell lives to write.
/// </summary>
internal static class ProofReplayScope
{
    #region Constants

    /// <summary>The record the scope's first process writes, in the job's folder.</summary>
    public const string RECORD = ".scope-record";

    /// <summary>The scope's memory bound when the caps name none (a program of the compiled form a package gives no memory cap).</summary>
    public const string NO_MEMORY_MAX = "infinity";

    /// <summary>The time systemd gives the scope past the wall cap before it ends it.</summary>
    public const long GRACE_SECONDS = 60;

    /// <summary>The prefix of a scope's unit: a random part follows, which names nothing of the machine.</summary>
    public const string UNIT_PREFIX = "wit-proof-";

    /// <summary>The shell that is the scope's first process.</summary>
    public const string SHELL = "/bin/sh";

    /// <summary>The program that gives a program a cleared environment where no sandbox does.</summary>
    public const string ENV = "/usr/bin/env";

    /// <summary>
    /// What the scope's first process runs: its record, the program with its arguments as given, the
    /// kernel's counts of the scope (read by the shell itself, with no other program), and the
    /// program's status as its own.
    /// </summary>
    public const string HOLDER =
        "r=$1; shift; echo started > \"$r\"; \"$@\"; s=$?; "
        + "read -r g < /proc/self/cgroup; e=\"/sys/fs/cgroup${g#0::}/memory.events\"; "
        + "if [ -r \"$e\" ]; then while read -r k v; do case \"$k\" in oom_kill|oom_group_kill) echo \"$k $v\" >> \"$r\";; esac; done < \"$e\"; fi; "
        + "exit $s";

    /// <summary>The name the holder runs under, as its <c>$0</c>.</summary>
    public const string HOLDER_NAME = "wit-proof-holder";

    /// <summary>The variables of the node's own environment that lead <c>systemd-run</c> to the user's systemd.</summary>
    public static readonly IReadOnlyList<string> BUS_VARIABLES = ["XDG_RUNTIME_DIR", "DBUS_SESSION_BUS_ADDRESS"];

    #endregion

    #region Functions

    /// <summary>
    /// The arguments of <c>systemd-run</c> that start a scope of the user's around a command.
    /// </summary>
    /// <param name="unit">The scope's unit, without its <c>.scope</c>.</param>
    /// <param name="caps">The caps.</param>
    /// <param name="record">The record of the scope's first process.</param>
    /// <param name="command">The command: a program by its full path and its arguments.</param>
    /// <returns>The arguments.</returns>
    public static List<string> Arguments(string unit, ProofCapsData caps, string record, IReadOnlyList<string> command)
    {
        ArgumentNullException.ThrowIfNull(unit);
        ArgumentNullException.ThrowIfNull(caps);
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(command);

        return
        [
            "--user", "--scope", "--quiet", "--collect", "--unit=" + unit,
            "-p", "MemoryMax=" + (caps.MemoryBytes > 0 ? caps.MemoryBytes.ToString(CultureInfo.InvariantCulture) : NO_MEMORY_MAX),
            "-p", "MemorySwapMax=0",
            "-p", "RuntimeMaxSec=" + (caps.WallSeconds + GRACE_SECONDS).ToString(CultureInfo.InvariantCulture),
            "-p", "OOMPolicy=continue",
            "--", SHELL, "-c", HOLDER, HOLDER_NAME, record, .. command
        ];
    }

    /// <summary>A program with a cleared environment of its own: what runs in the scope where no sandbox clears it.</summary>
    /// <param name="environment">The whole environment of the program.</param>
    /// <param name="program">The program.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <returns>The command.</returns>
    public static List<string> Cleared(IReadOnlyDictionary<string, string> environment, string program, IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(environment);

        return [ENV, "-i", .. environment.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value), program, .. arguments];
    }

    /// <summary>
    /// The environment of <c>systemd-run</c> itself: the program's, and what leads to the user's systemd
    /// from the node's own. The program behind it never sees the latter: a sandbox or <c>env -i</c> clears it.
    /// </summary>
    /// <param name="environment">The program's environment.</param>
    /// <param name="own">Reads a variable of the node's environment; null: the process's.</param>
    /// <returns>The environment.</returns>
    public static Dictionary<string, string> Environment(IReadOnlyDictionary<string, string> environment, Func<string, string?>? own = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        own ??= System.Environment.GetEnvironmentVariable;

        var variables = new Dictionary<string, string>(environment, StringComparer.Ordinal);
        foreach (var name in BUS_VARIABLES)
        {
            if (own(name) is { Length: > 0 } value)
                variables[name] = value;
        }

        if (!variables.ContainsKey(BUS_VARIABLES[0]) && UserRuntime() is { } runtime)
            variables[BUS_VARIABLES[0]] = runtime;

        return variables;
    }

    /// <summary>A new unit's name: the prefix and 24 random hexadecimal digits.</summary>
    /// <returns>The name.</returns>
    public static string NewUnit()
    {
        return UNIT_PREFIX + Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(12));
    }

    #endregion

    #region Tools

    /// <summary>The user's runtime folder where systemd keeps its bus, when there is one.</summary>
    private static string? UserRuntime()
    {
        if (OperatingSystem.IsWindows())
            return null;

        var folder = "/run/user/" + Uid().ToString(CultureInfo.InvariantCulture);
        return Directory.Exists(folder) ? folder : null;
    }

    [System.Runtime.InteropServices.DllImport("libc")]
    private static extern uint getuid();

    private static uint Uid()
    {
        try
        {
            return getuid();
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            return uint.MaxValue;
        }
    }

    #endregion
}
