using System.Diagnostics;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// What hears a long run of the pool in the tests: it says every fifty items how far the run is,
/// and hands everything on to another listener, when there is one.
/// </summary>
internal sealed class ProofPoolProgressLog : IProofPoolProgress
{
    #region Constants

    private const int EVERY = 50;

    #endregion

    #region Fields

    private readonly IProofPoolProgress? m_inner;
    private readonly int m_items;
    private readonly Stopwatch m_watch = Stopwatch.StartNew();
    private int m_done;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the listener.
    /// </summary>
    /// <param name="inner">The listener everything is handed on to; null: none.</param>
    /// <param name="items">How many items the run has.</param>
    public ProofPoolProgressLog(IProofPoolProgress? inner, int items)
    {
        m_inner = inner;
        m_items = items;
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public void Sent(int process, int index)
    {
        m_inner?.Sent(process, index);
    }

    /// <inheritdoc />
    public void Done(ProofPoolRow row)
    {
        m_inner?.Done(row);
        var done = Interlocked.Increment(ref m_done);
        if (done % EVERY == 0)
            TestContext.Progress.WriteLine($"pool: {done} of {m_items} in {m_watch.Elapsed.TotalSeconds:F0} s");
    }

    #endregion
}
