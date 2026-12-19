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
    private readonly long m_growth;
    private readonly Func<long>? m_free;
    private bool m_capActed;
    private long m_least = long.MaxValue;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the watch.
    /// </summary>
    /// <param name="floor">The commit the machine keeps free, in bytes.</param>
    /// <param name="growth">What the page files may still grow by, in bytes, read once before the run.</param>
    /// <param name="free">Reads the free commit in place of the system; null: the system's figures.</param>
    public ProofProcessMeterCommit(long floor, long growth, Func<long>? free = null)
    {
        m_floor = floor;
        m_growth = Math.Max(0, growth);
        m_free = free;
    }

    #endregion

    #region Functions

    /// <summary>The commit the machine can still charge now: the limit, the growth of the page files, less the charge; -1 when unknown.</summary>
    /// <param name="growth">What the page files may still grow by.</param>
    /// <returns>The bytes, or -1.</returns>
    public static long Free(long growth)
    {
        var info = new PERFORMANCE_INFORMATION { cb = (uint)Marshal.SizeOf<PERFORMANCE_INFORMATION>() };
        if (!K32GetPerformanceInfo(ref info, info.cb))
            return -1;

        var page = (long)info.PageSize;
        return ((long)info.CommitLimit - (long)info.CommitTotal) * page + growth;
    }

    #endregion

    #region IProofProcessMeter

    /// <inheritdoc />
    public long Sample(ProofProcessTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var free = m_free?.Invoke() ?? Free(m_growth);
        if (free >= 0)
        {
            m_least = Math.Min(m_least, free);
            if (free < m_floor)
                m_capActed = true;
        }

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

    #region Properties

    /// <inheritdoc />
    public bool CapActed => m_capActed;

    /// <inheritdoc />
    public long Peak => 0;

    /// <summary>The least free commit seen during the run, in bytes; <see cref="long.MaxValue"/> when none was read.</summary>
    public long LeastFree => m_least;

    /// <summary>The floor the watch holds the machine to.</summary>
    public long Floor => m_floor;

    #endregion
}
