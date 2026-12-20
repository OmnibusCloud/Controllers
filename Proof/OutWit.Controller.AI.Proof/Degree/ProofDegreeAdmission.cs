using System.Diagnostics;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// One admission for every program of the toolchain the controller runs on an item, a challenge or a
/// confirmation in a process: a pooled process, a fresh run of an item, an export, a challenge's
/// elaboration and export, each of which holds the profile, and the comparator, which holds two
/// exports and no profile. The client runs several packages at once, so a degree read when a batch
/// starts reserves nothing; this does. Every such process takes a share before it starts and gives it
/// back when its tree has ended, and no more shares are out at once than the machine's figures hold
/// (<see cref="ProofDegree"/>): a share of the profile's size, or a share of a size of its own.
/// <para>
/// What the machine holds is read from its figures. A reading taken while the admission holds no
/// share sees none of the controller's processes and is the only one that counts, up or down. A
/// reading taken while shares are out may only raise what is held: every share out is counted in it
/// as a process whose memory the figures do not show yet, so a process that has started and shows
/// its memory is counted twice, and the raise errs low. The figures are read when the admission is
/// first asked; again whenever a request would otherwise wait or be refused, so a machine that gives
/// memory back late after other work (Windows returns commit as processes are torn down) admits as
/// soon as it has; and again when no share is out and the last reading is older than
/// <see cref="DEFAULT_STALE"/>, so that a machine that changed between two batches is seen as it is
/// now. A share given back and asked for again at once is not read for: right after a process ends
/// its memory may not be back yet. Whatever the memory holds, no more shares are out than the
/// machine has cores, or than the ceiling of a node.
/// </para>
/// <para>
/// A request that can never fit (the machine's memory in all is below one such process) is refused
/// with the reason in words. One that can fit later waits, for a share given back or the next
/// reading, until it is cancelled; but not for ever while nothing of the controller's runs: when no
/// share was out for as long as <see cref="DEFAULT_PATIENCE"/> and the machine still had no room, its
/// memory is another program's, and the request is refused, as is every further one until a share
/// fits again.
/// </para>
/// <para>
/// How many processes may run and how many may begin at once are two questions on Windows. The figures
/// count what the page files may still grow by as commit that can be charged, which is right for the
/// first; but a page file grows only when the charge comes to the limit, and a process that asks for
/// commit meanwhile may be denied it: a dozen processes that import the profile in the same second ask
/// for a hundred gibibytes. So a process that begins with the import asks for its share with
/// <see cref="EnterImport"/>, and while others are being charged for theirs it waits until the commit
/// free then, without the growth, holds what those have still to be charged and the whole of its own, or
/// until they have been charged (<see cref="ProofDegree.HoldsImport"/>): where the page files must grow,
/// they grow for one process at a time, and the next begins some seconds after it, not when its import
/// has ended. The wait ends as imports do: each has a cap. On Linux and macOS nobody waits for an import.
/// </para>
/// </summary>
internal sealed class ProofDegreeAdmission
{
    #region Constants

    /// <summary>How long a waiting request waits for a share given back before the figures are read again.</summary>
    public static readonly TimeSpan DEFAULT_REREAD = TimeSpan.FromSeconds(5);

    /// <summary>How old a reading may be and still serve a request made while no share is out.</summary>
    public static readonly TimeSpan DEFAULT_STALE = TimeSpan.FromMinutes(1);

    /// <summary>How long a request that waits for the imports of others waits before the commit is read again: a process is charged for its import within seconds.</summary>
    public static readonly TimeSpan IMPORT_REREAD = TimeSpan.FromMilliseconds(500);

    /// <summary>How long a request waits on a machine where no share is out before it is refused.</summary>
    public static readonly TimeSpan DEFAULT_PATIENCE = TimeSpan.FromMinutes(10);

    #endregion

    #region Fields

    private readonly object m_lock = new();
    private readonly Func<ProofDegreeMachine> m_machine;
    private readonly long m_growth;
    private readonly TimeSpan m_reread;
    private readonly TimeSpan m_stale;
    private readonly TimeSpan m_patience;
    private readonly Stopwatch m_clock = Stopwatch.StartNew();

    // The reading taken while no share was out, and those after it that hold more.
    private readonly List<ProofDegreeMachine> m_readings = [];

    // The shares of the processes that are inside their import of the profile.
    private readonly List<ProofDegreeShare> m_importing = [];

    private TimeSpan m_readAt;
    private TimeSpan m_idleSince;
    private int m_held;
    private int m_small;
    private long m_beside;
    private bool m_exhausted;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes an admission over a machine's figures.
    /// </summary>
    /// <param name="machine">Reads the machine's figures now.</param>
    /// <param name="growth">How far above its import a pooled process may grow before it is recycled, in bytes: each process is counted with it.</param>
    /// <param name="reread">How long a waiting request waits before the figures are read again; null: <see cref="DEFAULT_REREAD"/>.</param>
    /// <param name="stale">How old a reading may be and still serve a request made while no share is out; null: <see cref="DEFAULT_STALE"/>.</param>
    /// <param name="patience">How long a request waits while no share is out; null: <see cref="DEFAULT_PATIENCE"/>.</param>
    /// <exception cref="ArgumentNullException">The reader is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The growth or the age is negative, or a wait is not positive.</exception>
    public ProofDegreeAdmission(Func<ProofDegreeMachine> machine, long growth = ProofPoolOptions.DEFAULT_RECYCLE_GROWTH, TimeSpan? reread = null, TimeSpan? stale = null, TimeSpan? patience = null)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentOutOfRangeException.ThrowIfNegative(growth);
        m_reread = reread ?? DEFAULT_REREAD;
        m_stale = stale ?? DEFAULT_STALE;
        m_patience = patience ?? DEFAULT_PATIENCE;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(m_reread, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(m_stale, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(m_patience, TimeSpan.Zero);

        m_machine = machine;
        m_growth = growth;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Asks for a share for one Lean process of the profile, and waits for one when the machine holds no more now.
    /// </summary>
    /// <param name="token">Cancels the wait.</param>
    /// <returns>A share to dispose when the process's tree has ended; or a refusal, or a cancel, with the reason.</returns>
    public ProofDegreeShare Enter(CancellationToken token = default)
    {
        return Enter(0, import: false, token);
    }

    /// <summary>
    /// Asks for a share for one Lean process of the profile that begins with its import and says when that has ended
    /// (<see cref="ProofDegreeShare.Imported"/>), and waits for one when the machine holds no more now, or no more imports
    /// at once.
    /// </summary>
    /// <param name="token">Cancels the wait.</param>
    /// <returns>A share to dispose when the process's tree has ended; or a refusal, or a cancel, with the reason.</returns>
    public ProofDegreeShare EnterImport(CancellationToken token = default)
    {
        return Enter(0, import: true, token);
    }

    /// <summary>
    /// Asks for a share for one process that begins with the import of the profile and may hold more than that, a share of
    /// its own size, and waits for one when the machine holds no more now, or no more imports at once.
    /// </summary>
    /// <param name="bytes">What the process may hold; 0: no more than one of the profile.</param>
    /// <param name="token">Cancels the wait.</param>
    /// <returns>A share to dispose when the process's tree has ended; or a refusal, or a cancel, with the reason.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The bytes are negative.</exception>
    public ProofDegreeShare EnterImport(long bytes, CancellationToken token = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        return Enter(bytes, import: true, token);
    }

    /// <summary>
    /// Asks for a share for one process that does not hold the profile, of a size of its own, and waits
    /// for one when the machine holds no more now.
    /// </summary>
    /// <param name="bytes">What the process may hold; 0: it is one of the profile.</param>
    /// <param name="token">Cancels the wait.</param>
    /// <returns>A share to dispose when the process's tree has ended; or a refusal, or a cancel, with the reason.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The bytes are negative.</exception>
    public ProofDegreeShare Enter(long bytes, CancellationToken token = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);
        return Enter(bytes, import: false, token);
    }

    /// <summary>How many processes of a kind the machine holds now beside the shares that are out, and why.</summary>
    /// <param name="bytes">What a process may hold; 0: one of the profile.</param>
    /// <returns>The answer, by the figures read now.</returns>
    public ProofDegreeAnswer Ask(long bytes = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);

        lock (m_lock)
            return Answer(m_machine(), bytes);
    }

    /// <summary>
    /// How many processes of a kind the machine holds at once when every share that is out now has been given back: how
    /// many may ask for one at a time. What begins while other work holds the machine is so given as many places as it
    /// can use later, and the admission holds each back until there is room for it.
    /// </summary>
    /// <param name="bytes">What a process may hold; 0: one of the profile.</param>
    /// <returns>The processes; 0 when the machine holds none.</returns>
    public int Places(long bytes = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytes);

        lock (m_lock)
        {
            var beside = Answer(m_machine(), bytes).Degree;
            return Out == 0 ? beside : Math.Max(beside, m_readings.Max(reading => Alone(reading, bytes)));
        }
    }

    /// <summary>A process has ended its import, and the requests that wait for it are woken. Called by its share.</summary>
    /// <param name="share">The share; one that is not inside an import changes nothing.</param>
    internal void Imported(ProofDegreeShare share)
    {
        lock (m_lock)
        {
            if (m_importing.Remove(share))
                Monitor.PulseAll(m_lock);
        }
    }

    /// <summary>Wakes the requests that wait: a cancel came, or a process has been charged for its import.</summary>
    internal void Wake()
    {
        lock (m_lock)
            Monitor.PulseAll(m_lock);
    }

    /// <summary>Gives a share back and wakes the requests that wait. Called by a share when it is disposed.</summary>
    /// <param name="share">The share.</param>
    internal void Release(ProofDegreeShare share)
    {
        var bytes = share.Bytes;
        lock (m_lock)
        {
            Debug.Assert(bytes == 0 ? m_held > 0 : m_small > 0, "a share was given back that was not out");
            m_importing.Remove(share);
            if (bytes == 0)
                m_held = Math.Max(0, m_held - 1);
            else
            {
                m_small = Math.Max(0, m_small - 1);
                m_beside = Math.Max(0, m_beside - bytes);
            }

            if (Out == 0)
                m_idleSince = m_clock.Elapsed;

            Monitor.PulseAll(m_lock);
        }
    }

    #endregion

    #region Tools

    private ProofDegreeShare Enter(long bytes, bool import, CancellationToken token)
    {
        using var wake = token.Register(Wake);
        lock (m_lock)
        {
            if (m_readings.Count == 0 || (Out == 0 && m_clock.Elapsed - m_readAt > m_stale))
                Read();

            var asked = m_clock.Elapsed;
            while (true)
            {
                // Beside other imports a reading of this moment decides, not those the budget is kept from.
                var beside = import && m_importing.Count > 0 && m_readings[^1].Platform == ProofDegreePlatform.Windows;
                if (!beside && Fits(bytes))
                    return Give(bytes, import);

                // It would wait or be refused: the figures are read again first.
                var now = Read();
                var fits = Fits(bytes);
                if (fits && (!beside || ProofDegree.HoldsImport(now, [.. m_importing.Select(share => share.Charged)])))
                    return Give(bytes, import);

                var answer = Answer(now, bytes);
                if (answer.Limit == ProofDegreeLimit.Machine)
                    return ProofDegreeShare.Refused(answer.Reason);

                if (token.IsCancellationRequested)
                    return ProofDegreeShare.Cancelled(answer.Reason);

                if (Out == 0 && (m_exhausted || m_clock.Elapsed - (asked > m_idleSince ? asked : m_idleSince) >= m_patience))
                {
                    m_exhausted = true;
                    return ProofDegreeShare.Refused(answer.Reason);
                }

                Monitor.Wait(m_lock, fits && m_reread > IMPORT_REREAD ? IMPORT_REREAD : m_reread);
                if (token.IsCancellationRequested)
                    return ProofDegreeShare.Cancelled(answer.Reason);
            }
        }
    }

    /// <summary>Reads the figures: while no share is out they are what counts; while shares are out they only add to it.</summary>
    private ProofDegreeMachine Read()
    {
        var machine = m_machine();
        m_readAt = m_clock.Elapsed;
        if (Out == 0)
            m_readings.Clear();

        if (!m_readings.Any(reading => Holds(reading, machine)))
        {
            m_readings.RemoveAll(reading => Holds(machine, reading));
            m_readings.Add(machine);
        }

        return machine;
    }

    /// <summary>Whether a reading holds at least what another one does.</summary>
    private static bool Holds(ProofDegreeMachine one, ProofDegreeMachine other)
    {
        return one.AvailableMemory >= other.AvailableMemory && one.CommitLimit + one.PageFileGrowth - one.CommitCharge >= other.CommitLimit + other.PageFileGrowth - other.CommitCharge;
    }

    /// <summary>Whether one more process fits beside the shares that are out, by any reading that counts.</summary>
    private bool Fits(long bytes)
    {
        return m_readings.Any(reading => Out < Math.Min(Math.Max(1, reading.Cores), ProofDegree.CEILING) && Answer(reading, bytes).Degree > 0);
    }

    /// <summary>What a reading says of one kind of process, with every share that is out counted as if the reading did not show it.</summary>
    private ProofDegreeAnswer Answer(ProofDegreeMachine reading, long bytes)
    {
        return bytes == 0 ? ProofDegree.Of(reading, m_growth, m_held, m_beside) : ProofDegree.Small(reading, bytes, m_growth, m_held, m_beside);
    }

    /// <summary>What a reading taken while no share was out, or after it, says of one kind of process on a machine with no share out.</summary>
    private int Alone(ProofDegreeMachine reading, long bytes)
    {
        return (bytes == 0 ? ProofDegree.Of(reading, m_growth) : ProofDegree.Small(reading, bytes, m_growth)).Degree;
    }

    private ProofDegreeShare Give(long bytes, bool import)
    {
        var reason = Answer(m_readings[^1], bytes).Reason;
        m_exhausted = false;
        if (bytes == 0)
            m_held++;
        else
        {
            m_small++;
            m_beside += bytes;
        }

        var share = ProofDegreeShare.Given(this, bytes, reason);
        if (import)
            m_importing.Add(share);

        return share;
    }

    #endregion

    #region Properties

    /// <summary>The admission of the process: every program the controller runs on a package's work takes its share here.</summary>
    public static ProofDegreeAdmission Shared { get; } = new(ProofDegreeMachine.Current);

    /// <summary>How long a waiting request waits before the figures are read again.</summary>
    public TimeSpan Reread => m_reread;

    /// <summary>How many shares are out now, of either kind.</summary>
    public int Held
    {
        get
        {
            lock (m_lock)
                return Out;
        }
    }

    /// <summary>How many processes are inside their import of the profile now.</summary>
    public int Importing
    {
        get
        {
            lock (m_lock)
                return m_importing.Count;
        }
    }

    /// <summary>How many processes of the profile the machine holds at once by the readings that count; -1 before the first.</summary>
    public int Budget
    {
        get
        {
            lock (m_lock)
                return m_readings.Count == 0 ? -1 : m_readings.Max(reading => ProofDegree.Of(reading, m_growth).Degree);
        }
    }

    private int Out => m_held + m_small;

    #endregion
}
