using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// The challenges whose exports the confirmations are made with, and those that go out once more.
/// <list type="bullet">
/// <item><b>First</b>, one entry a challenge key that has an accepted row to confirm, in the order the set first names
/// it. A challenge nobody solved is never exported.</item>
/// <item><b>Once more</b>, the keys two machines did not settle (<see cref="ProofChallengeRuling.IsOpen"/>), each under
/// the index it had, which is its place in the challenges' plan.</item>
/// </list>
/// </summary>
internal static class ProofPlanChallenges
{
    #region Functions

    /// <summary>Makes the packages of the challenges.</summary>
    /// <param name="ledger">The run's ledger, with the third opinions in it; for those that go out once more with the challenges too.</param>
    /// <param name="fanOut">The challenges, or those that go out once more.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The packages; none when nothing is to be confirmed, or two machines settled every challenge.</returns>
    /// <exception cref="InvalidOperationException">The ledger is not of this set, or its records cannot be used.</exception>
    /// <exception cref="IOException">A file could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<IReadOnlyList<ProofBatchData>> RunAsync(ProofLedger ledger, ProofFanOut fanOut, ProofHostCall call)
    {
        var open = fanOut == ProofFanOut.RECHALLENGES ? await OpenAsync(ledger, call.Cancellation).ConfigureAwait(false) : null;
        if (open is { Count: 0 })
            return [];

        using var spool = new ProofEntrySpool<ProofChallengeEntryData>(call.Folder);
        var keys = new HashSet<ProofKeyBytes>();
        await ProofAskedRows.ReadAsync(ledger, call.Blobs, call.Cancellation, (row, _) =>
        {
            var key = ProofKeyBytes.Of(row.Key!);
            var index = spool.Count;
            if ((open == null || open.TryGetValue(key, out index)) && keys.Add(key))
                spool.Append(new ProofChallengeEntryData { Index = index, Key = row.Key!, Challenge = row.Item!.Challenge, Open = [.. row.Item.Open] });
        }).ConfigureAwait(false);

        if (open != null && spool.Count != open.Count)
            throw new InvalidOperationException("The run's ledger was not made from this item set: they do not hold the same challenges.");

        return await ProofDealtPackages.PublishAsync(spool, fanOut, entry => entry.Index, ledger.Data.Options, call.Blobs, call.Folder, call.Cancellation).ConfigureAwait(false);
    }

    #endregion

    #region Tools

    /// <summary>The challenges two machines did not settle, by their keys: the place each has in the challenges' plan.</summary>
    private static async Task<Dictionary<ProofKeyBytes, int>> OpenAsync(ProofLedger ledger, CancellationToken cancellation)
    {
        var open = new Dictionary<ProofKeyBytes, int>();
        using var rulings = await ProofChallengeRulings.OpenAsync(ledger).ConfigureAwait(false);
        while (rulings.Next() is var (index, ruling))
        {
            cancellation.ThrowIfCancellationRequested();
            if (ruling.IsOpen)
                open.Add(ProofKeyBytes.Of(ruling.Key), index);
        }

        return open;
    }

    #endregion
}
