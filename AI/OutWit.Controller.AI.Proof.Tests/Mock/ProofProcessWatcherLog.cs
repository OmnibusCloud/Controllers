using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Counts what a runner says of a program while it runs.
/// </summary>
internal sealed class ProofProcessWatcherLog : IProofProcessWatcher
{
    #region Fields

    private int m_spoken;
    private int m_samples;

    #endregion

    #region IProofProcessWatcher

    /// <inheritdoc />
    public void Spoke()
    {
        Interlocked.Increment(ref m_spoken);
    }

    /// <inheritdoc />
    public void Sampled(long memory)
    {
        Interlocked.Increment(ref m_samples);
    }

    #endregion

    #region Properties

    /// <summary>How many times it said that the program had written its first output.</summary>
    public int Spoken => Volatile.Read(ref m_spoken);

    /// <summary>How many samples of the memory it gave.</summary>
    public int Samples => Volatile.Read(ref m_samples);

    #endregion
}
