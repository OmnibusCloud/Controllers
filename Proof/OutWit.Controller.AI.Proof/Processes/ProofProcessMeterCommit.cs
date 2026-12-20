using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using OutWit.Controller.AI.Proof.Degree;
using static OutWit.Controller.AI.Proof.Degree.ProofDegreeNative;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// Watches the machine's free commit beside a tree that runs in its Job Object (Windows). The
/// job's cap holds the tree's own commit; but a machine whose commit runs out fails allocations in
/// every process, the system's own among them, and a cap on one tree does not see it coming. So
/// the commit that can still be charged (the limit, what the page files may still grow by, less
/// the charge) is read at every sample, and when it falls below the floor the tree is ended as by
/// its memory cap. The tree's memory is what its job says.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed class ProofProcessMeterCommit : IProofProcessMeter
{
    #region Fields

    private readonly long m_floor;
    private readonly Func<long> m_readGrowth;
    private readonly Func<(long Limit, long Charge)?> m_read;
    private long m_limit = -1;
    private long m_growth;
    private bool m_capActed;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the watch.
    /// </summary>
    /// <param name="floor">The commit the machine keeps free, in bytes.</param>
    /// <param name="growth">Reads what the page files may still grow by, in bytes.</param>
    /// <param name="commit">Reads the commit's limit and what is charged of it, in bytes, in place of the system; null: the system's figures.</param>
    public ProofProcessMeterCommit(long floor, Func<long> growth, Func<(long Limit, long Charge)?>? commit = null)
    {
        ArgumentNullException.ThrowIfNull(growth);

        m_floor = floor;
        m_readGrowth = growth;
        m_read = commit ?? Read;
    }

    #endregion

    #region Functions

    /// <summary>
    /// The commit the machine can still charge now: the limit, the growth of the page files, less the charge; -1 when
    /// unknown. Where a page file grew, the limit has what it grew by, and what it may still grow by is less by as much:
    /// the growth is read again whenever the limit is another than it was.
    /// </summary>
    /// <returns>The bytes, or -1.</returns>
    public long Free()
    {
        if (m_read() is not { } commit)
            return -1;

        if (commit.Limit != m_limit)
        {
            m_growth = Math.Max(0, m_readGrowth());
            m_limit = commit.Limit;
        }

        return commit.Limit - commit.Charge + m_growth;
    }

    #endregion

    #region IProofProcessMeter

    /// <inheritdoc />
    public long Sample(ProofProcessTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        if (Free() is >= 0 and var free && free < m_floor)
            m_capActed = true;

        return tree.SampleMemory();
    }

    /// <inheritdoc />
    public void Ended(ProofProcessTree tree)
    {
    }

    /// <inheritdoc />
    public void Sweep()
    {
    }

    #endregion

    #region Tools

    private static (long Limit, long Charge)? Read()
    {
        var info = new PERFORMANCE_INFORMATION { cb = (uint)Marshal.SizeOf<PERFORMANCE_INFORMATION>() };
        if (!K32GetPerformanceInfo(ref info, info.cb))
            return null;

        var page = (long)info.PageSize;
        return ((long)info.CommitLimit * page, (long)info.CommitTotal * page);
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public bool CapActed => m_capActed;

    /// <inheritdoc />
    public long Peak => 0;

    /// <summary>The floor the watch holds the machine to.</summary>
    public long Floor => m_floor;

    #endregion
}
