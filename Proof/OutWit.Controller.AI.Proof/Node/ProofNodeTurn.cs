namespace OutWit.Controller.AI.Proof.Node;

/// <summary>A package's turn to work on a node; disposed, it is the next package's.</summary>
internal sealed class ProofNodeTurn : IDisposable
{
    #region Fields

    private SemaphoreSlim? m_turns;

    #endregion

    #region Constructors

    /// <summary>Takes a turn that was given.</summary>
    /// <param name="turns">What it goes back to.</param>
    public ProofNodeTurn(SemaphoreSlim turns)
    {
        m_turns = turns;
    }

    #endregion

    #region IDisposable

    /// <summary>Gives the turn back, once.</summary>
    public void Dispose()
    {
        Interlocked.Exchange(ref m_turns, null)?.Release();
    }

    #endregion
}
