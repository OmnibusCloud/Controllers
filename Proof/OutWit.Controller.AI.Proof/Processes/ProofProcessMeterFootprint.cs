using System.Runtime.Versioning;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// Measures a verification's tree on macOS: the physical footprint of the group's processes, which is what they hold
/// and the system cannot take back without writing it somewhere (their dirty pages, compressed ones among them).
/// <para>
/// The resident memory is another figure there. A page a program has given back stays resident until the system wants
/// it, so on a Mac with much memory free the resident memory of the comparator's tree stood at 14.1 GiB while the tree
/// held 11.4 (12.4 at its peak): a cap of 13.5 GiB ended on that Mac what it had let pass on a day with less memory free. The footprint
/// is also what a scope's anonymous memory is on Linux (<see cref="ProofProcessMeterScope"/>): none of the files the
/// system keeps mapped for the tree.
/// </para>
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed class ProofProcessMeterFootprint : IProofProcessMeter
{
    #region Fields

    private long m_peak;

    #endregion

    #region IProofProcessMeter

    /// <inheritdoc />
    public long Sample(ProofProcessTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var footprint = ProofProcessMemoryPosix.GroupFootprint(tree.Id);
        m_peak = Math.Max(m_peak, footprint);
        return footprint;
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
    public bool CapActed => false;

    /// <inheritdoc />
    public long Peak => m_peak;

    /// <inheritdoc />
    public bool IsOwnMeasure => true;

    #endregion
}
