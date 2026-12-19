using System.Text.Json;
using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// What <c>Proof.Certify</c> does: settles a <c>replay</c> whose every round is in, and writes its four documents (the
/// certificate, the report, the integrity document and the provenance) from the one settled state, holds them to each
/// other by the rules anyone can hold them to (<see cref="ProofDocumentsValidator"/>), and stores them. From then on the
/// ledger names its documents and no round, no answer: the submitter of a finished job can read its variables, and the
/// documents are what there is to read.
/// </summary>
internal static class ProofReplayCertify
{
    #region Constants

    /// <summary>The certificate.</summary>
    public const string CERTIFICATE = "certificate";

    /// <summary>The report.</summary>
    public const string REPORT = ProofRunDocuments.REPORT;

    /// <summary>The integrity document.</summary>
    public const string INTEGRITY = ProofRunDocuments.INTEGRITY;

    /// <summary>The provenance.</summary>
    public const string PROVENANCE = ProofRunDocuments.PROVENANCE;

    /// <summary>The documents of a replay, in the order they are written.</summary>
    public static readonly IReadOnlyList<string> ALL = [CERTIFICATE, REPORT, INTEGRITY, PROVENANCE];

    /// <summary>The violations a failed run names; the rest are counted.</summary>
    private const int NAMED = 5;

    #endregion

    #region Functions

    /// <summary>
    /// Certifies a run.
    /// </summary>
    /// <param name="run">The run's ledger.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The ledger with the documents, and the alarms the integrity document raises.</returns>
    /// <exception cref="InvalidOperationException">A round is missing, the run was certified, or the documents do not hold together (a fault of the controller's).</exception>
    public static async Task<(Guid BlobId, IReadOnlyList<string> Alarms)> RunAsync(Guid run, ProofHostCall call)
    {
        var ledger = await ProofReplayLedger.OpenAsync(run, call.Blobs).ConfigureAwait(false);
        ledger.EnsureWhole();
        call.Report(0, "writing the certificate");

        var folder = Path.Combine(call.Folder, $"{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var alarms = Write(ledger, folder);
            var documents = new List<ProofLedgerDocumentData>();
            foreach (var word in ALL)
            {
                var path = Path.Combine(folder, FileName(word));
                documents.Add(new ProofLedgerDocumentData
                {
                    Word = word,
                    Sha256 = ProofPackageCodec.HashFile(path),
                    Bytes = new FileInfo(path).Length,
                    BlobId = await call.Blobs.UploadFileAsync(path).ConfigureAwait(false)
                });
            }

            ledger.Data.Rounds = [];
            ledger.Data.Documents = documents;
            var blobId = await ledger.StoreAsync(call.Folder).ConfigureAwait(false);
            call.Report(1, "the certificate is written");
            return (blobId, alarms);
        }
        finally
        {
            ProofNodeFolders.Remove(folder);
        }
    }

    /// <summary>
    /// Writes a run's four documents into a folder, read back and held to each other.
    /// </summary>
    /// <param name="ledger">The run's ledger, every round in.</param>
    /// <param name="folder">The folder.</param>
    /// <returns>The alarms the integrity document raises.</returns>
    /// <exception cref="InvalidOperationException">The documents do not hold together.</exception>
    public static IReadOnlyList<string> Write(ProofReplayLedger ledger, string folder)
    {
        ArgumentNullException.ThrowIfNull(ledger);

        var state = ProofReplayState.Of(ledger);
        var certificate = Model.Writing.ProofCertificateDocument.Settle(ProofReplayCertificate.Data(ledger, state), state);
        var provenance = ProofReplayIntegrity.Provenance(ledger);
        var copies = ProofReplayCertificate.Copies(ledger);
        var options = ledger.Data.Inputs.Options;

        using (var stream = File.Create(Path.Combine(folder, FileName(CERTIFICATE))))
            ProofCertificateWriter.Write(stream, certificate, state);

        using (var stream = File.Create(Path.Combine(folder, FileName(REPORT))))
            ProofReportWriter.WriteReplay(stream, provenance, options, certificate, copies);

        using (var stream = File.Create(Path.Combine(folder, FileName(INTEGRITY))))
            ProofIntegrityWriter.WriteReplay(stream, ProofReplayIntegrity.Of(ledger), state, copies);

        using (var stream = File.Create(Path.Combine(folder, FileName(PROVENANCE))))
            ProofProvenanceWriter.WriteReplay(stream, provenance, options, certificate);

        using var written = Read(folder, CERTIFICATE);
        using var report = Read(folder, REPORT);
        using var integrity = Read(folder, INTEGRITY);
        using var stated = Read(folder, PROVENANCE);
        var violations = ProofDocumentsValidator.ReplayRun(written.RootElement, report.RootElement, integrity.RootElement, stated.RootElement);
        if (violations.Count > 0)
            throw new InvalidOperationException("The replay's documents do not hold together, which is a fault of the controller and not of the submission: "
                                                + string.Join("; ", violations.Take(NAMED).Select(violation => violation.Detail))
                                                + (violations.Count > NAMED ? $"; and {violations.Count - NAMED} more." : "."));

        return [.. integrity.RootElement.GetProperty("alarms").EnumerateArray().Select(alarm => alarm.GetString()!)];
    }

    /// <summary>The name a document's blob has: what a person sees who downloads it.</summary>
    /// <param name="word">The document's word.</param>
    /// <returns>The name.</returns>
    public static string FileName(string word)
    {
        return $"proof-{word}.json";
    }

    #endregion

    #region Tools

    private static JsonDocument Read(string folder, string word)
    {
        using var stream = File.OpenRead(Path.Combine(folder, FileName(word)));
        return JsonDocument.Parse(stream);
    }

    #endregion
}
