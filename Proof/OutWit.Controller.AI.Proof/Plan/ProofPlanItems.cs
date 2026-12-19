using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// The items that go out again: those without an answer (the repairs), the samples of settled ones that rest on one
/// machine's word and the accepted ones whose export another item shares (the re-checks), those three more machines
/// are asked about (the third opinions), and the acceptances whose export the confirmations refused at the pre-check
/// (the reviews). Which they are is the rulings' matter (<see cref="ProofRowRuling"/>, <see cref="ProofRecheckSamples"/>,
/// <see cref="ProofPlanSharedExports"/>, <see cref="ProofPlanReviews"/>); here they are read from the set once more and
/// dealt into packages as the first ones were.
/// </summary>
internal static class ProofPlanItems
{
    #region Functions

    /// <summary>Makes the packages of a fan-out of items.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="fanOut">The repairs, the re-checks, the third opinions or the reviews.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The packages; none when nothing goes out again.</returns>
    /// <exception cref="InvalidOperationException">The ledger is not of this set, or its records cannot be used.</exception>
    /// <exception cref="IOException">A file could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<IReadOnlyList<ProofBatchData>> RunAsync(ProofLedger ledger, ProofFanOut fanOut, ProofHostCall call)
    {
        var chosen = fanOut == ProofFanOut.RECHECKS ? await RechecksAsync(ledger, call).ConfigureAwait(false)
            : fanOut == ProofFanOut.REVIEWS ? await ProofPlanReviews.ChooseAsync(ledger, call).ConfigureAwait(false)
            : await ChooseAsync(ledger, fanOut, call.Cancellation).ConfigureAwait(false);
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

    #endregion

    #region Tools

    /// <summary>The items the repairs or the third opinions ask for again, in order.</summary>
    private static async Task<IReadOnlyList<int>> ChooseAsync(ProofLedger ledger, ProofFanOut fanOut, CancellationToken cancellation)
    {
        Func<ProofRowRuling, bool> isChosen = fanOut == ProofFanOut.REPAIRS ? ruling => ruling.NeedsRepair : ruling => ruling.Cause != null;

        var chosen = new List<int>();
        using var rulings = await ProofRowRulings.OpenAsync(ledger).ConfigureAwait(false);
        while (rulings.Next() is { } ruling)
        {
            cancellation.ThrowIfCancellationRequested();
            if (isChosen(ruling))
                chosen.Add(ruling.Index);
        }

        return chosen;
    }

    /// <summary>The items checked again: what the two samples chose, and the accepted ones of a shared export, in order.</summary>
    private static async Task<IReadOnlyList<int>> RechecksAsync(ProofLedger ledger, ProofHostCall call)
    {
        var shared = new ProofPlanSharedExports();
        var samples = await ProofRecheckSamples.OfAsync(ledger, call.Cancellation, ruling =>
        {
            if (ruling.StoodExport is { } digest)
                shared.Add(ruling.Index, digest, ruling.IsEligibleAccepted);
        }).ConfigureAwait(false);

        var path = await call.Blobs.GetLocalPathAsync(ledger.Data.ItemsBlobId).ConfigureAwait(false);
        return [.. samples.Sampled.Concat(samples.SampledAccepted).Concat(shared.Choose(path, call.Cancellation)).Distinct().Order()];
    }

    #endregion
}
