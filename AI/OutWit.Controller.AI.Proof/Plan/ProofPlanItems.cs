using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// The items that go out again: those without an answer (the repairs), the sample of settled ones that rest on one
/// machine's word (the re-checks), and those three more machines are asked about (the third opinions). Which they
/// are is the rulings' matter (<see cref="ProofRowRuling"/>); here they are read from the set once more and dealt
/// into packages as the first ones were.
/// </summary>
internal static class ProofPlanItems
{
    #region Functions

    /// <summary>Makes the packages of a fan-out of items.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="fanOut">The repairs, the re-checks or the third opinions.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The packages; none when nothing goes out again.</returns>
    /// <exception cref="InvalidOperationException">The ledger is not of this set, or its records cannot be used.</exception>
    /// <exception cref="IOException">A file could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<IReadOnlyList<ProofBatchData>> RunAsync(ProofLedger ledger, ProofFanOut fanOut, ProofHostCall call)
    {
        var chosen = await ChooseAsync(ledger, fanOut, call.Cancellation).ConfigureAwait(false);
        if (chosen.Count == 0)
            return [];

        using var spool = new ProofEntrySpool<ProofItemData>(call.Folder);
        var path = await call.Blobs.GetLocalPathAsync(ledger.Data.ItemsBlobId).ConfigureAwait(false);
        ProofPlanSetScan.Read(path, call.Cancellation, row =>
        {
            if (spool.Count < chosen.Count && chosen[spool.Count] == row.Index)
                spool.Append(row.Item!);
        });

        if (spool.Count != chosen.Count)
            throw new InvalidOperationException("The run's ledger was not made from this item set: they do not hold the same items.");

        return await ProofDealtPackages.PublishAsync(spool, fanOut, item => item.Index, ledger.Data.Options, call.Blobs, call.Folder, call.Cancellation).ConfigureAwait(false);
    }

    /// <summary>The items a fan-out asks for again.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="fanOut">The repairs, the re-checks or the third opinions.</param>
    /// <param name="cancellation">The job's cancellation.</param>
    /// <returns>Their indices, in order.</returns>
    /// <exception cref="InvalidOperationException">The ledger's records cannot be used.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<IReadOnlyList<int>> ChooseAsync(ProofLedger ledger, ProofFanOut fanOut, CancellationToken cancellation)
    {
        Func<ProofRowRuling, bool> isChosen = fanOut == ProofFanOut.REPAIRS ? ruling => ruling.NeedsRepair
            : fanOut == ProofFanOut.RECHECKS ? ruling => ruling.IsEligible
            : ruling => ruling.Cause != null;

        var chosen = new List<int>();
        using var rulings = await ProofRowRulings.OpenAsync(ledger).ConfigureAwait(false);
        while (rulings.Next() is { } ruling)
        {
            cancellation.ThrowIfCancellationRequested();
            if (isChosen(ruling))
                chosen.Add(ruling.Index);
        }

        return fanOut == ProofFanOut.RECHECKS ? ProofSample.Rechecked(ledger.Data.Seed, chosen, ledger.Data.Options.RecheckRate) : chosen;
    }

    #endregion
}
