using System.Globalization;
using System.Runtime.Versioning;
using static OutWit.Controller.AI.Proof.Processes.ProofProcessPosix;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// Measures a tree by its processes' parents (Linux): the resident memory of the program and of
/// every process below it, found from the lines of <c>/proc</c>, wherever they stand. A process
/// group does not hold a program that makes a session of its own, as bubblewrap makes for what it
/// sandboxes; its descendants are still the tree's. The processes seen are kept with the time they
/// started, and what is left of them when the tree is ended is ended too: a number the system gave
/// to another process since is left alone.
/// </summary>
internal sealed class ProofProcessMeterTree : IProofProcessMeter
{
    #region Constants

    private const string PROC = "/proc";

    // The fields of /proc/<pid>/stat behind the command's closing parenthesis, from 0: state, ppid, ..., starttime (19), ..., rss (21).
    private const int PARENT_FIELD = 1;
    private const int START_FIELD = 19;
    private const int RESIDENT_FIELD = 21;

    #endregion

    #region Fields

    private readonly Dictionary<int, long> m_seen = [];
    private long m_peak;

    #endregion

    #region Functions

    /// <summary>
    /// The processes of a tree in a table of every process: the root and every process whose parent is in the tree.
    /// </summary>
    /// <param name="root">The tree's first process.</param>
    /// <param name="processes">Every process: its parent.</param>
    /// <returns>The tree's processes, the root first.</returns>
    public static List<int> Below(int root, IReadOnlyDictionary<int, int> processes)
    {
        ArgumentNullException.ThrowIfNull(processes);

        var children = new Dictionary<int, List<int>>();
        foreach (var (pid, parent) in processes)
        {
            if (!children.TryGetValue(parent, out var list))
                children[parent] = list = [];

            list.Add(pid);
        }

        var tree = new List<int>();
        if (!processes.ContainsKey(root))
            return tree;

        // Iterative: a tree is never walked by recursion.
        var pending = new Stack<int>();
        var visited = new HashSet<int>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var pid = pending.Pop();
            if (!visited.Add(pid))
                continue;

            tree.Add(pid);
            if (children.TryGetValue(pid, out var below))
            {
                foreach (var child in below)
                    pending.Push(child);
            }
        }

        return tree;
    }

    #endregion

    #region Tools

    /// <summary>Every process's parent, start and resident pages, as <c>/proc</c> gives them; a process that ended while it was read is left out.</summary>
    private static Dictionary<int, (int Parent, long Start, long Pages)> Processes()
    {
        var processes = new Dictionary<int, (int, long, long)>();
        try
        {
            foreach (var folder in Directory.EnumerateDirectories(PROC))
            {
                var name = Path.GetFileName(folder);
                if (!int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var pid))
                    continue;

                if (Stat(pid) is { } stat)
                    processes[pid] = stat;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }

        return processes;
    }

    /// <summary>One process's parent, start and resident pages; null when it cannot be read.</summary>
    private static (int Parent, long Start, long Pages)? Stat(int pid)
    {
        string line;
        try
        {
            line = File.ReadAllText(Path.Combine(PROC, pid.ToString(CultureInfo.InvariantCulture), "stat"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        // pid (comm) state ppid ...: the name may hold anything, so the fields are read behind its last parenthesis.
        var end = line.LastIndexOf(')');
        if (end < 0)
            return null;

        var fields = line[(end + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return fields.Length > RESIDENT_FIELD
               && int.TryParse(fields[PARENT_FIELD], NumberStyles.None, CultureInfo.InvariantCulture, out var parent)
               && long.TryParse(fields[START_FIELD], NumberStyles.None, CultureInfo.InvariantCulture, out var start)
               && long.TryParse(fields[RESIDENT_FIELD], NumberStyles.None, CultureInfo.InvariantCulture, out var pages)
            ? (parent, start, pages)
            : null;
    }

    #endregion

    #region IProofProcessMeter

    /// <inheritdoc />
    public long Sample(ProofProcessTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var processes = Processes();
        var page = (long)Environment.SystemPageSize;
        long total = 0;
        foreach (var pid in Below(tree.Id, processes.ToDictionary(pair => pair.Key, pair => pair.Value.Parent)))
        {
            var (_, start, pages) = processes[pid];
            total += pages * page;
            m_seen[pid] = start;
        }

        m_peak = Math.Max(m_peak, total);
        return total;
    }

    /// <inheritdoc />
    public void Ended(ProofProcessTree tree)
    {
    }

    /// <inheritdoc />
    [UnsupportedOSPlatform("windows")]
    public void Sweep()
    {
        foreach (var (pid, start) in m_seen)
        {
            if (Stat(pid) is { } stat && stat.Start == start)
                kill(pid, SIGKILL);
        }
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public bool CapActed => false;

    /// <inheritdoc />
    public long Peak => m_peak;

    #endregion
}
