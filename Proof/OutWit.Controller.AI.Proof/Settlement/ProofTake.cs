using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What <c>Proof.Take</c> does: reads what a fan-out returned (<see cref="ProofIntake"/>), adds it to the run's
/// ledger, and stores the ledger anew. The ledger it was given stays as it is, so the activity can be run again.
/// </summary>
internal static class ProofTake
{
    #region Functions

    /// <summary>
    /// Takes a fan-out in.
    /// </summary>
    /// <param name="run">The run's ledger.</param>
    /// <param name="fanOut">The fan-out.</param>
    /// <param name="sent">The packages it sent.</param>
    /// <param name="returned">What came back.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The ledger with it, and what the fan-out came to.</returns>
    /// <exception cref="InvalidOperationException">The script's order or its collections are not a run's, the server's own blobs cannot be read again, or no machine could work on the run.</exception>
    /// <exception cref="IOException">A file of the server's own could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<(Guid BlobId, ProofLedgerSectionData Section)> RunAsync(Guid run, ProofFanOut fanOut, IReadOnlyList<ProofBatchData?> sent, IReadOnlyList<ProofResultBatchData?> returned,
        ProofHostCall call)
    {
        var ledger = await ProofLedger.OpenAsync(run, call.Blobs).ConfigureAwait(false);
        ledger.EnsureNext(fanOut);
        call.Report(0, ProofRunProgress.Reading(fanOut));

        var records = ProofLedger.RecordsPath(call.Folder);
        var section = await new ProofIntake(fanOut, ledger.Data.Options, call.Blobs).RunAsync(sent, returned, call.Folder, records, call.Cancellation).ConfigureAwait(false);
        await ledger.AddAsync(section, records).ConfigureAwait(false);
        if (fanOut == ProofFanOut.REPAIRS)
            ProofRunFaults.EnsureWorkable(ledger.Data);

        var blobId = await ledger.StoreAsync(call.Folder).ConfigureAwait(false);
        call.Report(1, ProofRunProgress.Taken(ledger.Data));
        return (blobId, section);
    }

    #endregion
}
