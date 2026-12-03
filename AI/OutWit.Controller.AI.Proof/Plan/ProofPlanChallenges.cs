using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// The challenges whose exports the confirmations are made with: one entry a challenge key that has an accepted row
/// to confirm, in the order the set first names it. A challenge nobody solved is never exported.
/// </summary>
internal static class ProofPlanChallenges
{
    #region Functions

    /// <summary>Makes the packages of the challenges.</summary>
    /// <param name="ledger">The run's ledger, with the third opinions in it.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The packages; none when nothing is to be confirmed.</returns>
    /// <exception cref="InvalidOperationException">The ledger is not of this set, or its records cannot be used.</exception>
    /// <exception cref="IOException">A file could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<IReadOnlyList<ProofBatchData>> RunAsync(ProofLedger ledger, ProofHostCall call)
    {
        using var spool = new ProofEntrySpool<ProofChallengeEntryData>(call.Folder);
        var keys = new HashSet<ProofKeyBytes>();
        await ProofAskedRows.ReadAsync(ledger, call.Blobs, call.Cancellation, (row, _) =>
        {
            if (keys.Add(ProofKeyBytes.Of(row.Key!)))
                spool.Append(new ProofChallengeEntryData { Index = spool.Count, Key = row.Key!, Challenge = row.Item!.Challenge, Open = [.. row.Item.Open] });
        }).ConfigureAwait(false);

        return await ProofDealtPackages.PublishAsync(spool, ProofFanOut.CHALLENGES, entry => entry.Index, ledger.Data.Options, call.Blobs, call.Folder, call.Cancellation).ConfigureAwait(false);
    }

    #endregion
}
