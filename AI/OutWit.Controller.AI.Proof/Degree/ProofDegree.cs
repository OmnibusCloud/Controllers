using System.Globalization;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// The degree of <c>check</c>: how many Lean processes of the profile (Mathlib whole) a machine
/// runs at once, from its figures. One process a core, never more than the ceiling of a node, and
/// never more than the memory holds, counted per system as each holds the profile:
/// <list type="bullet">
/// <item><b>Linux</b>: the profile's compiled files are mapped by every process and held once
/// (7.1 GiB of the page cache), and each process takes 0.6 GiB of its own beside them (a further
/// pooled process took 0.55-0.59 GiB of the available memory; a process that checks an item is 7.4
/// GiB resident, the files with its own). So: as many as fit in the memory available now once the
/// files are held, each counted at its own share and the growth a pooled process may reach before
/// it is recycled (1 GiB: <see cref="ProofPoolOptions.DEFAULT_RECYCLE_GROWTH"/>). A machine whose
/// whole memory holds not one is 0.</item>
/// <item><b>Windows</b>: two bounds, the lower decides. The commit: every process is charged the
/// whole mapping of the files (8.5 GiB a process that checks an item, and the growth), though the
/// processes share the files' pages in memory; the commit that can be charged is the limit now and
/// what the page files may still grow by (<see cref="ProofDegreePageFiles"/>), less the charge now.
/// The memory: the pages of the files the processes touch are held once
/// (<see cref="WINDOWS_MAPPED"/>), and each process holds <see cref="WINDOWS_PROCESS_OWN"/> of its
/// own and the growth beside them, all in the memory available now, so that the profile is never
/// held by paging. On the 16 GiB build runner the first pooled process took 3.4 GiB of the memory
/// available after its import, each further one 0.4-0.5 GiB, and eight items more took nothing
/// that showed; the system-managed page file grew by itself from 2.9 GiB to 18.1 GiB for three
/// processes. A machine whose whole memory holds not one is 0.</item>
/// <item><b>macOS</b>: as Linux (the files 4.7 GiB once, 0.8 GiB a process of its own, and the
/// growth), from 16 GB only: below it a process holds the profile only by paging (an import takes
/// minutes, an item minutes more).</item>
/// </list>
/// A degree of 0 says in its reason why the machine cannot run <c>check</c>, now or at all. The
/// admission (<see cref="ProofDegreeAdmission"/>) asks with the processes it has let start and
/// whose memory the figures may not show yet, so that each is counted as if it had none yet.
/// </summary>
internal static class ProofDegree
{
    #region Constants

    /// <summary>The most Lean processes of <c>check</c> on a node.</summary>
    public const int CEILING = 16;

    /// <summary>Linux: the profile's compiled files, mapped by every process and held once: 7.1 GiB.</summary>
    public static readonly long LINUX_MAPPED = Gibibytes(7.1);

    /// <summary>Linux: what a process holds of its own beside the files: 0.6 GiB.</summary>
    public static readonly long LINUX_PROCESS = Gibibytes(0.6);

    /// <summary>Windows: the commit a process that checks an item is charged: 8.5 GiB.</summary>
    public static readonly long WINDOWS_PROCESS = Gibibytes(8.5);

    /// <summary>Windows: the pages of the profile's files the processes touch, held once in memory, with the first process's own: 3.4 GiB, as measured.</summary>
    public static readonly long WINDOWS_MAPPED = Gibibytes(3.4);

    /// <summary>Windows: what a process holds in memory of its own beside the files' pages: 0.6 GiB.</summary>
    public static readonly long WINDOWS_PROCESS_OWN = Gibibytes(0.6);

    /// <summary>
    /// Windows: what a process may still have to be charged of <see cref="WINDOWS_PROCESS"/> and count as charged: 1 GiB. By
    /// then it has mapped the profile's files, which is what asks for commit by the gibibyte: on the 16 GiB build runner a
    /// process was charged nine tenths of its 8.0-8.5 GiB in the first 2-2.5 s of an import of 6-8 s. The rest it takes as it
    /// works, as every process does that has imported.
    /// </summary>
    public static readonly long WINDOWS_IMPORT_REST = Gibibytes(1);

    /// <summary>macOS: the profile's compiled files, held once: 4.7 GiB.</summary>
    public static readonly long MACOS_MAPPED = Gibibytes(4.7);

    /// <summary>macOS: what a process holds of its own beside the files: 0.8 GiB.</summary>
    public static readonly long MACOS_PROCESS = Gibibytes(0.8);

    /// <summary>macOS: the least memory a Mac must have in all: 15 GiB, which a machine sold as 16 GB has.</summary>
    public static readonly long MACOS_LEAST = Gibibytes(15);

    /// <summary>What a machine must have in all beside a process that does not hold the profile: 1 GiB, its system's own.</summary>
    public static readonly long SYSTEM = Gibibytes(1);

    #endregion

    #region Functions

    /// <summary>
    /// The degree of a machine.
    /// </summary>
    /// <param name="machine">Its figures.</param>
    /// <param name="growth">How far above its import a pooled process may grow before it is recycled, in bytes.</param>
    /// <param name="reserved">Processes of the profile already let start whose memory the figures are taken not to show: each is counted before the figures say how many more fit.</param>
    /// <param name="beside">The memory of other processes already let start, taken not to show either, in bytes.</param>
    /// <returns>The degree, what decided it, and why: how many more processes fit beside the reserved ones.</returns>
    /// <exception cref="ArgumentNullException">The machine is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The growth, the reserved processes or the memory beside them are negative.</exception>
    public static ProofDegreeAnswer Of(ProofDegreeMachine machine, long growth = ProofPoolOptions.DEFAULT_RECYCLE_GROWTH, int reserved = 0, long beside = 0)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentOutOfRangeException.ThrowIfNegative(growth);
        ArgumentOutOfRangeException.ThrowIfNegative(reserved);
        ArgumentOutOfRangeException.ThrowIfNegative(beside);

        var cores = Math.Max(1, machine.Cores);
        return machine.Platform switch
        {
            ProofDegreePlatform.Windows => Windows(machine, cores, growth, reserved, beside),
            ProofDegreePlatform.MacOS => ByMemory(machine, cores, reserved, beside, MACOS_MAPPED, MACOS_PROCESS + growth, MACOS_LEAST,
                $"below 16 GB macOS holds the profile only by paging (an import takes minutes)"),
            _ => ByMemory(machine, cores, reserved, beside, LINUX_MAPPED, LINUX_PROCESS + growth, LINUX_MAPPED + LINUX_PROCESS + growth,
                $"one Lean process of the profile needs {Shown(LINUX_MAPPED + LINUX_PROCESS + growth)} GiB")
        };
    }

    /// <summary>
    /// How many processes that do not hold the profile a machine runs at once: the toolchain's
    /// comparator, which reads two exports and imports nothing. Counted by their own memory alone, on
    /// Windows by their commit too, beside the processes of the profile that are out.
    /// </summary>
    /// <param name="machine">The machine's figures.</param>
    /// <param name="bytes">What one of them may hold.</param>
    /// <param name="growth">How far above its import a pooled process of the profile may grow.</param>
    /// <param name="reserved">Processes of the profile already let start, whose memory the figures are taken not to show.</param>
    /// <param name="beside">The memory of the others already let start, taken not to show either.</param>
    /// <returns>How many more fit, what decided it, and why.</returns>
    /// <exception cref="ArgumentNullException">The machine is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The bytes are not positive, or another figure is negative.</exception>
    public static ProofDegreeAnswer Small(ProofDegreeMachine machine, long bytes, long growth = ProofPoolOptions.DEFAULT_RECYCLE_GROWTH, int reserved = 0, long beside = 0)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(bytes);
        ArgumentOutOfRangeException.ThrowIfNegative(growth);
        ArgumentOutOfRangeException.ThrowIfNegative(reserved);
        ArgumentOutOfRangeException.ThrowIfNegative(beside);

        if (machine.TotalMemory < bytes + SYSTEM)
        {
            var (total, held, unit) = Shown(machine.TotalMemory, bytes);
            return Zero(ProofDegreeLimit.Machine, $"this machine cannot run it: it has {total} {unit} of memory, and the process may hold {held} {unit}");
        }

        var (mapped, own) = machine.Platform switch
        {
            ProofDegreePlatform.Windows => (WINDOWS_MAPPED, WINDOWS_PROCESS_OWN + growth),
            ProofDegreePlatform.MacOS => (MACOS_MAPPED, MACOS_PROCESS + growth),
            _ => (LINUX_MAPPED, LINUX_PROCESS + growth)
        };
        var memory = machine.AvailableMemory - beside - (reserved > 0 ? mapped + reserved * own : 0);
        var limit = ProofDegreeLimit.Memory;
        if (machine.Platform == ProofDegreePlatform.Windows)
        {
            var commit = machine.CommitLimit + machine.PageFileGrowth - machine.CommitCharge - beside - reserved * (WINDOWS_PROCESS + growth);
            limit = commit < memory ? ProofDegreeLimit.Commit : limit;
            memory = Math.Min(memory, commit);
        }

        var fit = memory <= 0 ? 0 : memory / bytes;
        var (left, each, units) = Shown(Math.Max(0, memory), bytes);
        var figures = $"{left} {units} are left for processes of {each} {units} each" + Reserved(reserved);
        return fit < 1
            ? Zero(limit, "this machine cannot run it now: " + figures)
            : Bound(Math.Max(1, machine.Cores), fit, limit, figures);
    }

    /// <summary>
    /// Whether a Windows machine holds one more import of the profile beside those that run, by the commit free now: the
    /// limit less the charge, and not what the page files may still grow by. A process is charged the whole mapping of the
    /// profile's files as it begins its import, and one that asks for commit while Windows grows a page file may be denied
    /// it, so those that are being charged together must fit into what is there. Each import that runs is counted with what
    /// it has still to be charged: what it has been charged already the figures show. Where none is being charged any more
    /// (<see cref="IsCharged"/>) the next begins whatever is free, and the page file grows for it alone. On the other systems
    /// nothing is charged.
    /// </summary>
    /// <param name="machine">The machine's figures now.</param>
    /// <param name="charged">The commit each process inside its import has been charged so far, in bytes.</param>
    /// <returns>True when it holds one more; always when none is being charged.</returns>
    /// <exception cref="ArgumentNullException">The machine or the charges are null.</exception>
    public static bool HoldsImport(ProofDegreeMachine machine, IReadOnlyCollection<long> charged)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(charged);

        if (machine.Platform != ProofDegreePlatform.Windows || charged.All(IsCharged))
            return true;

        var owed = charged.Sum(bytes => Math.Max(0, WINDOWS_PROCESS - bytes));
        return owed + WINDOWS_PROCESS <= machine.CommitLimit - machine.CommitCharge;
    }

    /// <summary>Whether a Windows process of the profile has been charged for the profile's files: all it will be but <see cref="WINDOWS_IMPORT_REST"/>.</summary>
    /// <param name="bytes">The commit it has been charged, in bytes.</param>
    /// <returns>True when it has.</returns>
    public static bool IsCharged(long bytes)
    {
        return bytes >= WINDOWS_PROCESS - WINDOWS_IMPORT_REST;
    }

    #endregion

    #region Tools

    private static ProofDegreeAnswer ByMemory(ProofDegreeMachine machine, int cores, int reserved, long beside, long mapped, long process, long least, string why)
    {
        if (machine.TotalMemory < least)
            return Zero(ProofDegreeLimit.Machine, $"this machine cannot run check: it has {Shown(machine.TotalMemory)} GiB of memory, and {why}");

        var room = machine.AvailableMemory - beside - mapped - reserved * process;
        var fit = room <= 0 ? 0 : room / process;
        var figures = $"{Shown(machine.AvailableMemory)} GiB of memory are available, of which the profile's files take {Shown(mapped)} GiB once "
            + $"and each Lean process {Shown(process)} GiB of its own (with the growth it may reach before it is recycled)" + Reserved(reserved);
        return fit < 1
            ? Zero(ProofDegreeLimit.Memory, "this machine cannot run check now: " + figures)
            : Bound(cores, fit, ProofDegreeLimit.Memory, figures);
    }

    /// <summary>Windows: the lower of what the commit that can be charged holds and what the memory available holds.</summary>
    private static ProofDegreeAnswer Windows(ProofDegreeMachine machine, int cores, long growth, int reserved, long beside)
    {
        var own = WINDOWS_PROCESS_OWN + growth;
        if (machine.TotalMemory < WINDOWS_MAPPED + own)
            return Zero(ProofDegreeLimit.Machine, $"this machine cannot run check: it has {Shown(machine.TotalMemory)} GiB of memory, "
                + $"and one Lean process of the profile needs {Shown(WINDOWS_MAPPED + own)} GiB without paging the profile");

        var charge = WINDOWS_PROCESS + growth;
        var chargeable = machine.CommitLimit + machine.PageFileGrowth - machine.CommitCharge;
        var free = chargeable - beside - reserved * charge;
        var byCommit = free <= 0 ? 0 : free / charge;
        var room = machine.AvailableMemory - beside - WINDOWS_MAPPED - reserved * own;
        var byMemory = room <= 0 ? 0 : room / own;

        var commit = $"{Shown(chargeable)} GiB of the machine's commit can be charged (the limit {Shown(machine.CommitLimit)} GiB, "
            + $"which the page files may grow by {Shown(machine.PageFileGrowth)} GiB, less {Shown(machine.CommitCharge)} GiB charged), "
            + $"and each Lean process is charged {Shown(charge)} GiB (with the growth it may reach before it is recycled)";
        var memory = $"{Shown(machine.AvailableMemory)} GiB of memory are available, of which the profile's files take {Shown(WINDOWS_MAPPED)} GiB once "
            + $"and each Lean process {Shown(own)} GiB of its own (with the growth)";
        var (fit, limit, figures) = byCommit <= byMemory
            ? (byCommit, ProofDegreeLimit.Commit, commit + "; " + memory)
            : (byMemory, ProofDegreeLimit.Memory, memory + "; " + commit);
        figures += Reserved(reserved);

        return fit < 1
            ? Zero(limit, "this machine cannot run check now: " + figures)
            : Bound(cores, fit, limit, figures);
    }

    /// <summary>The least of the cores, the ceiling and what the memory holds, and which of them it is.</summary>
    private static ProofDegreeAnswer Bound(int cores, long fit, ProofDegreeLimit resource, string figures)
    {
        var bound = Math.Min(cores, CEILING);
        if (fit < bound)
            return new ProofDegreeAnswer { Degree = (int)fit, Limit = resource, Reason = $"{Processes(fit)}: {figures}" };

        return cores > CEILING
            ? new ProofDegreeAnswer { Degree = CEILING, Limit = ProofDegreeLimit.Ceiling, Reason = $"{Processes(CEILING)}: the ceiling of a node; {figures}" }
            : new ProofDegreeAnswer { Degree = cores, Limit = ProofDegreeLimit.Cores, Reason = $"{Processes(cores)}: one a core; {figures}" };
    }

    private static ProofDegreeAnswer Zero(ProofDegreeLimit limit, string reason)
    {
        return new ProofDegreeAnswer { Degree = 0, Limit = limit, Reason = reason };
    }

    private static string Reserved(int reserved)
    {
        return reserved == 0 ? "" : $"; {Processes(reserved)} already let start, counted as if they held nothing yet";
    }

    private static string Processes(long count)
    {
        return count == 1 ? "1 process" : count.ToString(CultureInfo.InvariantCulture) + " processes";
    }

    private static string Shown(long bytes)
    {
        return (bytes / (double)(1L << 30)).ToString("F1", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Two figures that are compared, in GiB to one decimal; in MiB when they would read the same there ("13.5 GiB are
    /// left for processes of 13.5 GiB each" said nothing of why it did not fit), in bytes when they still would.
    /// </summary>
    private static (string First, string Second, string Unit) Shown(long first, long second)
    {
        if (first == second || Shown(first) != Shown(second))
            return (Shown(first), Shown(second), "GiB");

        return (first >> 20) != (second >> 20)
            ? ((first >> 20).ToString(CultureInfo.InvariantCulture), (second >> 20).ToString(CultureInfo.InvariantCulture), "MiB")
            : (first.ToString(CultureInfo.InvariantCulture), second.ToString(CultureInfo.InvariantCulture), "bytes");
    }

    private static long Gibibytes(double count)
    {
        return (long)(count * (1L << 30));
    }

    #endregion
}
