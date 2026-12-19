using System.Globalization;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// Measures a tree that runs in a systemd scope of its own (Linux, cgroup v2): the scope's
/// anonymous memory (<c>memory.stat</c>), which is the memory of every process in it and none of
/// the files the kernel caches for them, and the kernel's count of the processes it ended at the
/// scope's cap (<c>memory.events</c>). The scope's cap is the kernel's: it ends a process the moment
/// the scope's memory passes it, between two samples too. So the record that it acted is read
/// twice: at every sample while the scope is there, and from the file the scope's first process
/// writes when the program has ended (<see cref="Started"/>, <see cref="CapActed"/>), since a
/// scope whose processes have all ended is removed at once, with its counts.
/// <para>
/// The scope is found by its unit's name in the program's own line of <c>/proc/&lt;pid&gt;/cgroup</c>:
/// until <c>systemd-run</c> has moved itself into it, the line names another group and nothing is
/// read. What is left in the scope after the program is ended by the scope's own <c>cgroup.kill</c>. It
/// reads files alone, which no other system has: there it reads nothing.
/// </para>
/// </summary>
internal sealed class ProofProcessMeterScope : IProofProcessMeter
{
    #region Constants

    /// <summary>The line of the record that says the scope's first process ran.</summary>
    public const string STARTED = "started";

    /// <summary>The kernel's count of the processes it ended at the cap.</summary>
    public const string OOM_KILL = "oom_kill";

    /// <summary>The kernel's count of the times it ended the whole group at the cap.</summary>
    public const string OOM_GROUP_KILL = "oom_group_kill";

    private const string CGROUP_ROOT = "/sys/fs/cgroup";
    private const string UNIFIED = "0::";
    private const string ANONYMOUS = "anon";
    private const string EVENTS = "memory.events";
    private const string STAT = "memory.stat";
    private const string KILL = "cgroup.kill";

    #endregion

    #region Fields

    private readonly string m_scope;
    private readonly string m_record;
    private string? m_group;
    private long m_peak;
    private bool m_capActed;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the meter of one scope.
    /// </summary>
    /// <param name="unit">The scope's unit, without its <c>.scope</c>.</param>
    /// <param name="record">The file the scope's first process writes its record to.</param>
    public ProofProcessMeterScope(string unit, string record)
    {
        m_scope = "/" + unit + ".scope";
        m_record = record;
    }

    #endregion

    #region Functions

    /// <summary>Reads a record as the scope's first process writes it: whether it ran, and whether the kernel ended a process at the cap.</summary>
    /// <param name="lines">The record's lines.</param>
    /// <returns>Whether it ran, and whether the cap acted.</returns>
    public static (bool Started, bool CapActed) Read(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var started = false;
        var capActed = false;
        foreach (var line in lines)
        {
            var text = line.Trim();
            if (text == STARTED)
                started = true;
            else if (Count(text, OOM_KILL) > 0 || Count(text, OOM_GROUP_KILL) > 0)
                capActed = true;
        }

        return (started, capActed);
    }

    /// <summary>The count a line of <c>memory.events</c> or <c>memory.stat</c> gives a key; -1 when the line is of another key.</summary>
    /// <param name="line">The line: a key, a space, a number.</param>
    /// <param name="key">The key.</param>
    /// <returns>The number, or -1.</returns>
    public static long Count(string line, string key)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(key);

        return line.Length > key.Length + 1 && line.StartsWith(key, StringComparison.Ordinal) && line[key.Length] == ' '
               && long.TryParse(line.AsSpan(key.Length + 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var count)
            ? count
            : -1;
    }

    #endregion

    #region Tools

    /// <summary>The scope's folder of the cgroup file system, once the program runs in it; null before.</summary>
    private string? Group(int pid)
    {
        if (m_group != null)
            return m_group;

        try
        {
            foreach (var line in File.ReadLines($"/proc/{pid.ToString(CultureInfo.InvariantCulture)}/cgroup"))
            {
                if (line.StartsWith(UNIFIED, StringComparison.Ordinal) && line.EndsWith(m_scope, StringComparison.Ordinal))
                    m_group = CGROUP_ROOT + line[UNIFIED.Length..];
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }

        return m_group;
    }

    /// <summary>Reads the kernel's counts of the scope; a count above 0 is the cap's record.</summary>
    private void Events(string group)
    {
        foreach (var line in Lines(Path.Combine(group, EVENTS)))
        {
            if (Count(line, OOM_KILL) > 0 || Count(line, OOM_GROUP_KILL) > 0)
                m_capActed = true;
        }
    }

    private static IEnumerable<string> Lines(string path)
    {
        try
        {
            return File.ReadAllLines(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    #endregion

    #region IProofProcessMeter

    /// <inheritdoc />
    public long Sample(ProofProcessTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var group = Group(tree.Id);
        if (group == null)
            return 0;

        Events(group);
        long anonymous = 0;
        foreach (var line in Lines(Path.Combine(group, STAT)))
        {
            var count = Count(line, ANONYMOUS);
            if (count >= 0)
            {
                anonymous = count;
                break;
            }
        }

        m_peak = Math.Max(m_peak, anonymous);
        return anonymous;
    }

    /// <inheritdoc />
    public void Ended(ProofProcessTree tree)
    {
        if (m_group != null)
            Events(m_group);

        var (started, capActed) = Read(Lines(m_record));
        Started = started;
        m_capActed |= capActed;
    }

    /// <inheritdoc />
    public void Sweep()
    {
        if (m_group == null)
            return;

        try
        {
            var kill = Path.Combine(m_group, KILL);
            if (File.Exists(kill))
                File.WriteAllText(kill, "1");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // the scope is gone already, or this kernel has no such file: the group's kill was the last word
        }
    }

    #endregion

    #region Properties

    /// <summary>Whether the scope's first process wrote that it ran: false when the scope never started.</summary>
    public bool Started { get; private set; }

    /// <inheritdoc />
    public bool CapActed => m_capActed;

    /// <inheritdoc />
    public long Peak => m_peak;

    #endregion
}
