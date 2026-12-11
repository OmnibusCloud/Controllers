using OutWit.Controller.AI.Proof.Ledger;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The rulings of a run's items, in the set's order: the records of the five fan-outs of the items, read side by
/// side, so one item's answers are in memory at a time. The plans and the documents go through it alike. Once the
/// re-checks are in, the packages of the first fan-out in which a re-check found a lie are found first, from the
/// re-checked items alone: the other items of such a package are asked of three more machines. What the
/// confirmations were asked of is read as the rows stood before the reviews, which came after them.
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

    private readonly ProofLedgerReader? m_reviews;

    private readonly HashSet<int> m_lied;

    #endregion

    #region Constructors

    private ProofRowRulings(IReadOnlyList<ProofLedgerReader> readers, HashSet<int> lied)
    {
        m_items = readers[0];
        m_repairs = readers[1];
        m_rechecks = readers[2];
        m_disputes = readers[3];
        m_reviews = readers.Count > 4 ? readers[4] : null;
        m_lied = lied;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Opens the rulings of a run.
    /// </summary>
    /// <param name="ledger">The run's ledger; a fan-out that is not in yet has no records.</param>
    /// <param name="reviews">Whether the reviews are read too; false: the rows as they stood when the confirmations were planned.</param>
    /// <returns>The rulings.</returns>
    /// <exception cref="InvalidOperationException">The ledger's records cannot be used.</exception>
    public static async Task<ProofRowRulings> OpenAsync(ProofLedger ledger, bool reviews = true)
    {
        var lied = await LiedAsync(ledger).ConfigureAwait(false);
        ProofFanOut[] fanOuts = reviews
            ? [ProofFanOut.ITEMS, ProofFanOut.REPAIRS, ProofFanOut.RECHECKS, ProofFanOut.DISPUTES, ProofFanOut.REVIEWS]
            : [ProofFanOut.ITEMS, ProofFanOut.REPAIRS, ProofFanOut.RECHECKS, ProofFanOut.DISPUTES];
        return new ProofRowRulings(await ReadersAsync(ledger, fanOuts).ConfigureAwait(false), lied);
    }

    /// <summary>The next item's ruling.</summary>
    /// <returns>The ruling; null behind the last one.</returns>
    /// <exception cref="InvalidOperationException">The ledger's records cannot be used.</exception>
    public ProofRowRuling? Next()
    {
        return m_items.Next() is { } items
            ? ProofRowRuling.Of(items, m_repairs.At(items.Index), m_rechecks.At(items.Index), m_disputes.At(items.Index), m_lied.Contains(items.Package), m_reviews?.At(items.Index))
            : null;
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

    #region Tools

    /// <summary>
    /// The packages of the first fan-out in which a re-check found a lie: of the items it took, those whose first answer
    /// came in such a package and contradicts the two equal answers of the re-check.
    /// </summary>
    private static async Task<HashSet<int>> LiedAsync(ProofLedger ledger)
    {
        var lied = new HashSet<int>();
        var readers = await ReadersAsync(ledger, ProofFanOut.ITEMS, ProofFanOut.REPAIRS, ProofFanOut.RECHECKS).ConfigureAwait(false);
        try
        {
            while (readers[2].Next() is { } recheck)
            {
                var items = readers[0].At(recheck.Index) ?? throw new InvalidOperationException(OTHER_SET);
                var ruling = ProofRowRuling.Of(items, readers[1].At(recheck.Index), recheck);
                if (ruling.First == ruling.Items && ruling.RecheckFoundLie)
                    lied.Add(items.Package);
            }
        }
        finally
        {
            foreach (var reader in readers)
                reader.Dispose();
        }

        return lied;
    }

    private static async Task<IReadOnlyList<ProofLedgerReader>> ReadersAsync(ProofLedger ledger, params ProofFanOut[] fanOuts)
    {
        var opened = new List<ProofLedgerReader>();
        try
        {
            foreach (var fanOut in fanOuts)
                opened.Add(await ledger.ReadAsync(fanOut).ConfigureAwait(false));
        }
        catch
        {
            opened.ForEach(reader => reader.Dispose());
            throw;
        }

        return opened;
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
        m_reviews?.Dispose();
    }

    #endregion
}
