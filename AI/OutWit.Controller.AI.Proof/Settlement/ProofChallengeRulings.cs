using OutWit.Controller.AI.Proof.Ledger;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The rulings on a run's challenges, in the order of their plan: the records of both rounds read side by side, so one
/// challenge's answers are in memory at a time. The plans and the documents go through it alike.
/// </summary>
internal sealed class ProofChallengeRulings : IDisposable
{
    #region Fields

    private readonly ProofLedgerReader m_first;

    private readonly ProofLedgerReader m_again;

    #endregion

    #region Constructors

    private ProofChallengeRulings(ProofLedgerReader first, ProofLedgerReader again)
    {
        m_first = first;
        m_again = again;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Opens the rulings of a run.
    /// </summary>
    /// <param name="ledger">The run's ledger; a round that is not in yet has no records.</param>
    /// <returns>The rulings.</returns>
    /// <exception cref="InvalidOperationException">The ledger's records cannot be used.</exception>
    public static async Task<ProofChallengeRulings> OpenAsync(ProofLedger ledger)
    {
        var first = await ledger.ReadAsync(ProofFanOut.CHALLENGES).ConfigureAwait(false);
        try
        {
            return new ProofChallengeRulings(first, await ledger.ReadAsync(ProofFanOut.RECHALLENGES).ConfigureAwait(false));
        }
        catch
        {
            first.Dispose();
            throw;
        }
    }

    /// <summary>The next challenge's ruling, and its place in the challenges' plan.</summary>
    /// <returns>The ruling; null behind the last one.</returns>
    /// <exception cref="InvalidOperationException">The ledger's records cannot be used, or a place holds another challenge in the one round than in the other.</exception>
    public (int Index, ProofChallengeRuling Ruling)? Next()
    {
        if (m_first.Next() is not { } first)
            return null;

        var again = m_again.At(first.Index);
        if (again != null && !string.Equals(again.Key, first.Key, StringComparison.Ordinal))
            throw new InvalidOperationException("The run's ledger holds two challenges at one place of their plan.");

        return (first.Index, ProofChallengeRuling.Of(first, again));
    }

    #endregion

    #region IDisposable

    /// <summary>Closes the records.</summary>
    public void Dispose()
    {
        m_first.Dispose();
        m_again.Dispose();
    }

    #endregion
}
