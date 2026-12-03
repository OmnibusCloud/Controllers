using OutWit.Controller.AI.Proof.Degree;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// A machine whose figures a test sets and changes as it goes, for the admission
/// (<see cref="ProofDegreeAdmission"/>), which reads them through <see cref="Read"/> and counts the
/// readings; and figures of the kinds of machines the tests use.
/// </summary>
internal sealed class ProofDegreeFake
{
    #region Constants

    private const long GIB = 1L << 30;

    #endregion

    #region Fields

    private readonly object m_lock = new();
    private ProofDegreeMachine m_machine;
    private int m_reads;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a machine with figures.
    /// </summary>
    /// <param name="machine">The figures it starts with.</param>
    public ProofDegreeFake(ProofDegreeMachine machine)
    {
        m_machine = machine;
    }

    #endregion

    #region Functions

    /// <summary>The figures now, counted as a reading.</summary>
    /// <returns>The figures.</returns>
    public ProofDegreeMachine Read()
    {
        lock (m_lock)
        {
            m_reads++;
            return m_machine;
        }
    }

    /// <summary>An admission over this machine that reads its figures again after a short wait.</summary>
    /// <param name="reread">How long a waiting request waits before the figures are read again; null: 50 ms.</param>
    /// <param name="patience">How long a request waits while no share is out; null: longer than any test.</param>
    /// <returns>The admission.</returns>
    public ProofDegreeAdmission Admission(TimeSpan? reread = null, TimeSpan? patience = null)
    {
        return new ProofDegreeAdmission(Read, reread: reread ?? TimeSpan.FromMilliseconds(50), patience: patience);
    }

    /// <summary>An admission that never makes a process wait: a machine far larger than any test needs.</summary>
    /// <returns>The admission.</returns>
    public static ProofDegreeAdmission Roomy()
    {
        return new ProofDegreeFake(Linux(cores: 64, total: 1024, available: 1000)).Admission();
    }

    /// <summary>Figures of a Linux machine.</summary>
    /// <param name="cores">Its cores.</param>
    /// <param name="total">Its memory in all, in GiB.</param>
    /// <param name="available">Its memory available, in GiB.</param>
    /// <returns>The figures.</returns>
    public static ProofDegreeMachine Linux(int cores, double total, double available)
    {
        return new ProofDegreeMachine { Platform = ProofDegreePlatform.Linux, Cores = cores, TotalMemory = Bytes(total), AvailableMemory = Bytes(available) };
    }

    /// <summary>Figures of a Mac.</summary>
    /// <param name="cores">Its cores.</param>
    /// <param name="total">Its memory in all, in GiB.</param>
    /// <param name="available">Its memory available, in GiB.</param>
    /// <returns>The figures.</returns>
    public static ProofDegreeMachine Mac(int cores, double total, double available)
    {
        return new ProofDegreeMachine { Platform = ProofDegreePlatform.MacOS, Cores = cores, TotalMemory = Bytes(total), AvailableMemory = Bytes(available) };
    }

    /// <summary>Figures of a Windows machine.</summary>
    /// <param name="cores">Its cores.</param>
    /// <param name="total">Its memory in all, in GiB.</param>
    /// <param name="available">Its memory available, in GiB.</param>
    /// <param name="limit">Its commit limit, in GiB.</param>
    /// <param name="charge">Its commit charged, in GiB.</param>
    /// <param name="growth">How far its page files may still grow, in GiB.</param>
    /// <returns>The figures.</returns>
    public static ProofDegreeMachine Windows(int cores, double total, double available, double limit, double charge, double growth = 0)
    {
        return new ProofDegreeMachine
        {
            Platform = ProofDegreePlatform.Windows,
            Cores = cores,
            TotalMemory = Bytes(total),
            AvailableMemory = Bytes(available),
            CommitLimit = Bytes(limit),
            CommitCharge = Bytes(charge),
            PageFileGrowth = Bytes(growth)
        };
    }

    /// <summary>Gibibytes in bytes.</summary>
    /// <param name="gibibytes">The gibibytes.</param>
    /// <returns>The bytes.</returns>
    public static long Bytes(double gibibytes)
    {
        return (long)(gibibytes * GIB);
    }

    #endregion

    #region Properties

    /// <summary>The figures a reading gives; set them to change the machine.</summary>
    public ProofDegreeMachine Machine
    {
        get
        {
            lock (m_lock)
                return m_machine;
        }
        set
        {
            lock (m_lock)
                m_machine = value;
        }
    }

    /// <summary>How many times the figures were read.</summary>
    public int Reads
    {
        get
        {
            lock (m_lock)
                return m_reads;
        }
    }

    #endregion
}
