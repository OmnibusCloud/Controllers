using OutWit.Controller.AI.Proof.Ledger;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The rulings of a run's items, in the set's order: the records of the four fan-outs of the items, read side by
/// side, so one item's answers are in memory at a time. The plans and the documents go through it alike.
/// </summary>
internal sealed class ProofRowRulings : IDisposable
{
    #region Constants

    private const string OTHER_SET = "The run's ledger was not made from this item set: they do not hold the same items.";

    #endregion

    #region Fields

    private readonly ProofLedgerReader m_items;

    private readonly ProofLedgerReader m_repairs;

    private readonly ProofLedgerReader m_rechecks;

    private readonly ProofLedgerReader m_disputes;

    #endregion

    #region Constructors

    private ProofRowRulings(ProofLedgerReader items, ProofLedgerReader repairs, ProofLedgerReader rechecks, ProofLedgerReader disputes)
    {
        m_items = items;
        m_repairs = repairs;
        m_rechecks = rechecks;
        m_disputes = disputes;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Opens the rulings of a run.
    /// </summary>
    /// <param name="ledger">The run's ledger; a fan-out that is not in yet has no records.</param>
    /// <returns>The rulings.</returns>
    /// <exception cref="InvalidOperationException">The ledger's records cannot be used.</exception>
    public static async Task<ProofRowRulings> OpenAsync(ProofLedger ledger)
    {
        var opened = new List<ProofLedgerReader>();
        try
        {
            foreach (var fanOut in new[] { ProofFanOut.ITEMS, ProofFanOut.REPAIRS, ProofFanOut.RECHECKS, ProofFanOut.DISPUTES })
                opened.Add(await ledger.ReadAsync(fanOut).ConfigureAwait(false));
        }
        catch
        {
            opened.ForEach(reader => reader.Dispose());
            throw;
        }

        return new ProofRowRulings(opened[0], opened[1], opened[2], opened[3]);
    }

    /// <summary>The next item's ruling.</summary>
    /// <returns>The ruling; null behind the last one.</returns>
    /// <exception cref="InvalidOperationException">The ledger's records cannot be used.</exception>
    public ProofRowRuling? Next()
    {
        return m_items.Next() is { } items ? ProofRowRuling.Of(items, m_repairs.At(items.Index), m_rechecks.At(items.Index), m_disputes.At(items.Index)) : null;
    }

    /// <summary>The ruling of an item of the set, as the set is read beside the ledger.</summary>
    /// <param name="index">The item's place in the set.</param>
    /// <returns>The ruling.</returns>
    /// <exception cref="InvalidOperationException">The ledger is not of this set, or its records cannot be used.</exception>
    public ProofRowRuling Of(int index)
    {
        return Next() is { } ruling && ruling.Index == index ? ruling : throw new InvalidOperationException(OTHER_SET);
    }

    /// <summary>Holds the ledger to the set once the set is read to its end.</summary>
    /// <exception cref="InvalidOperationException">The ledger has an item the set does not.</exception>
    public void EnsureEnd()
    {
        if (Next() != null)
            throw new InvalidOperationException(OTHER_SET);
    }

    #endregion

    #region IDisposable

    /// <summary>Closes the records.</summary>
    public void Dispose()
    {
        m_items.Dispose();
        m_repairs.Dispose();
        m_rechecks.Dispose();
        m_disputes.Dispose();
    }

    #endregion
}
