using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// What the processes of one package cost the node: how many a cap ended, how many pooled ones died, and
/// the largest peak of memory. Counted from the threads of its entries.
/// </summary>
internal sealed class ProofPackageTally
{
    #region Fields

    private int m_kills;
    private int m_restarts;
    private long m_peak;

    #endregion

    #region Functions

    /// <summary>A process ended.</summary>
    /// <param name="execution">How, in the documents' words.</param>
    /// <param name="peak">Its peak of memory, in bytes; 0: not measured.</param>
    public void Ran(string execution, long peak)
    {
        if (execution is ProofResultWords.TIMEOUT or ProofResultWords.MEMORY_CAP)
            Interlocked.Increment(ref m_kills);

        long seen;
        while (peak > (seen = Volatile.Read(ref m_peak)) && Interlocked.CompareExchange(ref m_peak, peak, seen) != seen)
        {
        }
    }

    /// <summary>An item's process ended, or none was started for it.</summary>
    /// <param name="result">What it came to.</param>
    public void Ran(ProofCheckResult result)
    {
        Ran(result.Execution, result.Seconds, result.PeakMemory);
    }

    /// <summary>A process ended, or none was started: a cap ends only what runs.</summary>
    /// <param name="execution">How it ended.</param>
    /// <param name="seconds">How long it ran; 0: it was not started.</param>
    /// <param name="peak">Its peak of memory, in bytes; 0: not measured.</param>
    public void Ran(ProofCheckExecution execution, double seconds, long peak)
    {
        Ran(seconds > 0 ? ProofCheckWords.Of(execution) : "", peak);
    }

    /// <summary>Pooled processes a cap ended, whose items ran again in fresh ones.</summary>
    /// <param name="count">How many.</param>
    public void Killed(int count)
    {
        Interlocked.Add(ref m_kills, count);
    }

    /// <summary>Pooled processes that died or could not be trusted any more, and were replaced.</summary>
    /// <param name="count">How many.</param>
    public void Died(int count)
    {
        Interlocked.Add(ref m_restarts, count);
    }

    #endregion

    #region Properties

    /// <summary>The processes a cap ended.</summary>
    public int Kills => Volatile.Read(ref m_kills);

    /// <summary>The pooled processes that died.</summary>
    public int Restarts => Volatile.Read(ref m_restarts);

    /// <summary>The largest peak, in bytes; null: none was measured.</summary>
    public long? PeakBytes => Volatile.Read(ref m_peak) is > 0 and var peak ? peak : null;

    #endregion
}
