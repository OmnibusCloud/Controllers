using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Plan;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What <c>Proof.Settle</c> does: settles every row of the set from the run's ledger, writes the four documents,
/// holds them to each other, stores them, and gives a ledger that names them and holds no answer any more. Nothing
/// is asked of a machine and nothing is drawn: the same ledger gives the same documents, byte for byte.
/// </summary>
internal static class ProofSettle
{
    #region Functions

    /// <summary>
    /// Settles a run.
    /// </summary>
    /// <param name="run">The run's ledger, with every fan-out in it.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The ledger that names the documents.</returns>
    /// <exception cref="InvalidOperationException">The run is not whole or was settled, its ledger is not of its set, or the documents do not hold or cannot be stored: the words say which.</exception>
    /// <exception cref="IOException">A file of the server's own could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<Guid> RunAsync(Guid run, ProofHostCall call)
    {
        var ledger = await ProofLedger.OpenAsync(run, call.Blobs).ConfigureAwait(false);
        ledger.EnsureWhole();
        call.Report(0, ProofRunProgress.Settling(ledger.Data));

        using var documents = new ProofSettleDocuments(call.Folder);
        var tally = await WriteAsync(ledger, documents, call).ConfigureAwait(false);
        var alarms = documents.Hold(call.Cancellation);

        ledger.Settle(await documents.StoreAsync(call.Blobs).ConfigureAwait(false));
        var settled = await ledger.StoreAsync(call.Folder).ConfigureAwait(false);
        call.Report(1, ProofRunProgress.Settled(tally, alarms));
        return settled;
    }

    #endregion

    #region Tools

    private static async Task<ProofCheckTally> WriteAsync(ProofLedger ledger, ProofSettleDocuments documents, ProofHostCall call)
    {
        var counts = new ProofSettleCounts();
        var confirmations = await ProofSettleConfirmations.ReadAsync(ledger, counts, call).ConfigureAwait(false);
        var asked = await ProofAskedRows.OfAsync(ledger, call.Cancellation).ConfigureAwait(false);
        var samples = await ProofRecheckSamples.OfAsync(ledger, call.Cancellation).ConfigureAwait(false);
        var rows = new ProofSettleRows(ledger.Data.Options, asked, samples, confirmations, counts);
        var tally = new ProofCheckTally();
        var set = await call.Blobs.GetLocalPathAsync(ledger.Data.ItemsBlobId).ConfigureAwait(false);

        try
        {
            ProofPlanSetScan scan;
            using (var results = documents.Create(ProofRunDocuments.RESULTS))
            using (var rulings = await ProofRowRulings.OpenAsync(ledger).ConfigureAwait(false))
            {
                void Write(ProofResultsRowData row)
                {
                    ProofResultsWriter.Write(results, row, tally);
                    documents.EnsureSize(ProofRunDocuments.RESULTS, results.Position);
                }

                scan = ProofPlanSetScan.Read(set, call.Cancellation, row => Write(rows.Taken(row, rulings.Of(row.Index))), row => Write(ProofSettleRows.Refused(row)));
                rulings.EnsureEnd();
            }

            var integrity = counts.Of(ledger.Data.Sections);
            var provenance = ProofRunProvenance.Of(scan.Summary, integrity.CopiesMade > 0);
            using (var report = documents.Create(ProofRunDocuments.REPORT))
                ProofReportWriter.WriteCheck(report, provenance, ledger.Data.Options, Moved(ledger.Data), tally);

            using (var stream = documents.Create(ProofRunDocuments.INTEGRITY))
                ProofIntegrityWriter.WriteCheck(stream, integrity, provenance, tally);

            using (var stream = documents.Create(ProofRunDocuments.PROVENANCE))
                ProofProvenanceWriter.WriteCheck(stream, provenance, ledger.Data.Options, ProofRunProvenance.Profile);
        }
        catch (ProofDocumentException exception)
        {
            throw new InvalidOperationException($"The run's documents could not be written, which is a fault of the controller and not of the set: {string.Join("; ", exception.Problems)}.", exception);
        }

        return tally;
    }

    private static ProofCheckRunData Moved(ProofLedgerData ledger)
    {
        return new ProofCheckRunData
        {
            SampleSeed = ledger.Seed,
            PackageBytes = ledger.Sections.Sum(section => section.SentBytes),
            ResultBytes = ledger.Sections.Sum(section => section.ReturnedBytes),
            UploadedBytes = ledger.Sections.Sum(section => section.ExportedBytes),
            DownloadedBytes = ledger.Sections.Sum(section => section.FetchedBytes)
        };
    }

    #endregion
}
