using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// The items the reviews ask three more machines about (<see cref="ProofFanOut.REVIEWS"/>): every accepted row whose
/// confirmation two machines refused at the pre-check (<see cref="ProofConfirmRuling.IsRefusedAtPrecheck"/>), that is
/// every row that returned that export for that challenge. No honest checker returns such an export, so the item is
/// checked anew. A confirmation the comparator refused, or one that did not settle, sends nothing, and a run without
/// such a refusal sends nothing at all.
/// <para>
/// Under <c>confirm: sample</c> nothing is sent either. There the documents hold the rows whose confirmation was asked
/// to the sample the run's seed draws of the accepted rows as the results state them, and a row the reviews settled to
/// another verdict would leave the rows it was drawn from. Such an acceptance stays as its confirmation left it:
/// refused, never verified, with the alarm of an accepted row whose confirmation was refused.
/// </para>
/// </summary>
internal static class ProofPlanReviews
{
    #region Functions

    /// <summary>
    /// The items to review, in the set's order.
    /// </summary>
    /// <param name="ledger">The run's ledger, with the confirmations in it.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The items' indices; none when nothing is to be reviewed.</returns>
    /// <exception cref="InvalidOperationException">The ledger is not of this set, or its records cannot be used.</exception>
    /// <exception cref="IOException">A file could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<IReadOnlyList<int>> ChooseAsync(ProofLedger ledger, ProofHostCall call)
    {
        if (ledger.Data.Options.Confirm == ProofConfirm.Sample)
            return [];

        // The counts of the documents are made when the run is settled; here only the rulings are read.
        var confirmations = await ProofSettleConfirmations.ReadAsync(ledger, new ProofSettleCounts(), call).ConfigureAwait(false);
        var policy = ProofConfirmPolicy.Of(ledger.Data.Options.PermittedAxioms, ledger.Data.Options.AllowNative);
        var chosen = new List<int>();
        await ProofAskedRows.ReadAsync(ledger, call.Blobs, call.Cancellation, (row, exports) =>
        {
            if (policy.ConfirmationKey(row.Key!, exports[0].Sha256) is { } key && confirmations.IsRefusedAtPrecheck(key))
                chosen.Add(row.Index);
        }).ConfigureAwait(false);

        return chosen;
    }

    #endregion
}
