using System.Diagnostics;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// One admission for every Lean process of the profile the controller starts in a process: a
/// pooled process, a fresh run of an item, an export, a challenge's elaboration and export. The
/// client runs several packages at once, so a degree read when a batch starts reserves nothing;
/// this does. Every such process takes a share before it starts and gives it back when its tree
/// has ended, and no more shares are out at once than the machine's figures hold
/// (<see cref="ProofDegree"/>).
/// <para>
/// The budget of shares is read from the machine's figures. A reading taken while the admission
/// holds no share sees none of the controller's processes and sets the budget, up or down. A
/// reading taken while shares are out may only raise it, and counts every share out as a process
/// whose memory the figures do not show yet (<see cref="ProofDegree.Of"/> with the shares held
/// reserved): a process that has started shows its memory, so it is counted twice, and the raise
/// errs low. The figures are read when the admission is first asked; again whenever a request
/// would otherwise wait or be refused, so a machine that gives memory back late after other work
/// (Windows returns commit as processes are torn down) admits as soon as it has; and again when
/// no share is out and the last reading is older than <see cref="DEFAULT_STALE"/>, so that a
/// machine that changed between two batches is seen as it is now. A share given back and asked
/// for again at once is not read for: right after a process ends its memory may not be back yet.
/// </para>
/// <para>
/// A request that can never fit (the machine's memory in all is below one process) is refused
/// with the reason in words. One that can fit later waits, for a share given back or the next
/// reading, until it is cancelled.
/// </para>
/// </summary>
internal sealed class ProofDegreeAdmission
{
    #region Constants

    /// <summary>How long a waiting request waits for a share given back before the figures are read again.</summary>
    public static readonly TimeSpan DEFAULT_REREAD = TimeSpan.FromSeconds(5);

    /// <summary>How old a reading may be and still set the budget of a request made while no share is out.</summary>
    public static readonly TimeSpan DEFAULT_STALE = TimeSpan.FromMinutes(1);

    #endregion

    #region Fields

    private readonly object m_lock = new();
    private readonly Func<ProofDegreeMachine> m_machine;
    private readonly long m_growth;
    private readonly TimeSpan m_reread;
    private readonly TimeSpan m_stale;
    private readonly Stopwatch m_clock = Stopwatch.StartNew();
    private TimeSpan m_readAt;
    private int m_held;
    private int m_budget = -1;
    private ProofDegreeAnswer? m_answer;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes an admission over a machine's figures.
    /// </summary>
    /// <param name="machine">Reads the machine's figures now.</param>
    /// <param name="growth">How far above its import a pooled process may grow before it is recycled, in bytes: each process is counted with it.</param>
    /// <param name="reread">How long a waiting request waits before the figures are read again; null: <see cref="DEFAULT_REREAD"/>.</param>
    /// <param name="stale">How old a reading may be and still serve a request made while no share is out; null: <see cref="DEFAULT_STALE"/>.</param>
    /// <exception cref="ArgumentNullException">The reader is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The growth or the age is negative, or the wait is not positive.</exception>
    public ProofDegreeAdmission(Func<ProofDegreeMachine> machine, long growth = ProofPoolOptions.DEFAULT_RECYCLE_GROWTH, TimeSpan? reread = null, TimeSpan? stale = null)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentOutOfRangeException.ThrowIfNegative(growth);
        m_reread = reread ?? DEFAULT_REREAD;
        m_stale = stale ?? DEFAULT_STALE;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(m_reread, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(m_stale, TimeSpan.Zero);

        m_machine = machine;
        m_growth = growth;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Asks for a share for one Lean process, and waits for one when the machine holds no more now.
    /// </summary>
    /// <param name="token">Cancels the wait.</param>
    /// <returns>A share to dispose when the process's tree has ended; or a refusal, or a cancel, with the reason.</returns>
    public ProofDegreeShare Enter(CancellationToken token = default)
    {
        using var wake = token.Register(Wake);
        lock (m_lock)
        {
            if (m_budget < 0 || (m_held == 0 && m_clock.Elapsed - m_readAt > m_stale))
                Read();

            while (true)
            {
                if (m_held < m_budget)
                    return Give();

                // It would wait or be refused: the figures are read again first.
                Read();
                if (m_held < m_budget)
                    return Give();

                if (m_held == 0 && m_answer!.Limit == ProofDegreeLimit.Machine)
                    return ProofDegreeShare.Refused(m_answer.Reason);

                if (token.IsCancellationRequested)
                    return ProofDegreeShare.Cancelled(m_answer!.Reason);

                Monitor.Wait(m_lock, m_reread);
                if (token.IsCancellationRequested)
                    return ProofDegreeShare.Cancelled(m_answer!.Reason);
            }
        }
    }

    /// <summary>Gives a share back and wakes the requests that wait. Called by a share when it is disposed.</summary>
    internal void Release()
    {
        lock (m_lock)
        {
            Debug.Assert(m_held > 0, "a share was given back that was not out");
            m_held = Math.Max(0, m_held - 1);
            Monitor.PulseAll(m_lock);
        }
    }

    #endregion

    #region Tools

    /// <summary>Reads the figures: while no share is out they set the budget; while shares are out they may only raise it.</summary>
    private void Read()
    {
        var answer = ProofDegree.Of(m_machine(), m_growth, m_held);
        m_answer = answer;
        m_readAt = m_clock.Elapsed;
        m_budget = m_held == 0 ? answer.Degree : Math.Max(m_budget, m_held + answer.Degree);
    }

    private ProofDegreeShare Give()
    {
        m_held++;
        return ProofDegreeShare.Given(this, m_answer?.Reason ?? "");
    }

    private void Wake()
    {
        lock (m_lock)
            Monitor.PulseAll(m_lock);
    }

    #endregion

    #region Properties

    /// <summary>The admission of the process: every Lean process of the controller takes its share here.</summary>
    public static ProofDegreeAdmission Shared { get; } = new(ProofDegreeMachine.Current);

    /// <summary>How many shares are out now.</summary>
    public int Held
    {
        get
        {
            lock (m_lock)
                return m_held;
        }
    }

    /// <summary>How many shares the machine held at the last reading; -1 before the first.</summary>
    public int Budget
    {
        get
        {
            lock (m_lock)
                return m_budget;
        }
    }

    #endregion
}
