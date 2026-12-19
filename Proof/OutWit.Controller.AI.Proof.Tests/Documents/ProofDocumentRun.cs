using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The documents of one run as the writers write them, and the schemas they are held to: a check
/// run's results, report, integrity and provenance from its rows; a replay's certificate, report,
/// integrity and provenance from its settled certificate; the schemas read from the controller's
/// and the model package's <c>docs/</c>.
/// </summary>
internal static class ProofDocumentRun
{
    #region Constants

    /// <summary>The folder of the schemas of what a lab reads.</summary>
    public const string CONTROLLER_DOCS = "Proof/OutWit.Controller.AI.Proof/docs";

    /// <summary>The folder of the schemas of what a lab writes.</summary>
    public const string MODEL_DOCS = "Proof/OutWit.Controller.AI.Proof.Model/docs";

    /// <summary>The schemas of what a lab reads, by their documents' names.</summary>
    public static readonly IReadOnlyDictionary<string, string> OUTPUTS = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [ProofDocumentWords.RESULTS] = "proof-results.schema.json",
        [ProofDocumentWords.CERTIFICATE] = "proof-certificate.schema.json",
        [ProofDocumentWords.REPORT] = "proof-report.schema.json",
        [ProofDocumentWords.INTEGRITY] = "proof-integrity.schema.json",
        [ProofDocumentWords.PROVENANCE] = "proof-provenance.schema.json",
        [ProofDocumentWords.PROFILE] = "proof-profile.schema.json",
        [ProofDocumentWords.CAPABILITIES] = "proof-capabilities.schema.json"
    };

    /// <summary>The schemas of what a lab writes.</summary>
    public static readonly IReadOnlyList<string> INPUTS = ["proof-items.schema.json", "proof-replay-manifest.schema.json", "proof-challenge.schema.json"];

    #endregion

    #region Functions

    /// <summary>Writes the documents of a check run.</summary>
    public static CheckDocuments Check(IEnumerable<ProofResultsRowData> rows, ProofProvenanceData provenance, ProofIntegrityData ledger, ProofCheckOptionsData options, ProofProfileData profile,
        ProofCheckRunData? run = null)
    {
        var tally = new ProofCheckTally();
        using var results = new MemoryStream();
        foreach (var row in rows)
            ProofResultsWriter.Write(results, row, tally);

        var lines = Encoding.UTF8.GetString(results.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return new CheckDocuments(
            [.. lines],
            Text(stream => ProofReportWriter.WriteCheck(stream, provenance, options, run ?? ProofDocumentSamples.CheckRun(), tally)),
            Text(stream => ProofIntegrityWriter.WriteCheck(stream, ledger, provenance, tally)),
            Text(stream => ProofProvenanceWriter.WriteCheck(stream, provenance, options, profile)));
    }

    /// <summary>Writes the documents of a replay.</summary>
    public static ReplayDocuments Replay(ProofCertificateData certificate, ProofCertificateStateData state, IReadOnlyList<ProofVerificationResultData> copies,
        ProofProvenanceData provenance, ProofIntegrityData ledger, ProofReplayOptionsData options)
    {
        return new ReplayDocuments(
            Text(stream => ProofCertificateWriter.Write(stream, certificate, state)),
            Text(stream => ProofReportWriter.WriteReplay(stream, provenance, options, certificate, copies)),
            Text(stream => ProofIntegrityWriter.WriteReplay(stream, ledger, state, copies)),
            Text(stream => ProofProvenanceWriter.WriteReplay(stream, provenance, options, certificate)));
    }

    /// <summary>What a writer wrote, as text.</summary>
    public static string Text(Action<Stream> write)
    {
        using var stream = new MemoryStream();
        write(stream);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>The schema of a document a lab reads, by the document's name.</summary>
    public static ProofSchemaCheck Schema(string document)
    {
        return new ProofSchemaCheck(Parse(File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), CONTROLLER_DOCS, OUTPUTS[document]))));
    }

    /// <summary>The schema of what a lab writes, by its file's name.</summary>
    public static ProofSchemaCheck InputSchema(string file)
    {
        return new ProofSchemaCheck(Parse(File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), MODEL_DOCS, file))));
    }

    /// <summary>A JSON text as an element that outlives its document.</summary>
    public static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    #endregion

    #region Types

    /// <summary>The documents of a check run.</summary>
    public sealed record CheckDocuments(List<string> Results, string Report, string Integrity, string Provenance)
    {
        public IReadOnlyList<JsonElement> Rows => [.. Results.Select(Parse)];

        public IReadOnlyList<ProofViolationData> Violations()
        {
            return ProofDocumentsValidator.CheckRun(Rows, Parse(Report), Parse(Integrity), Parse(Provenance));
        }
    }

    /// <summary>The documents of a replay.</summary>
    public sealed record ReplayDocuments(string Certificate, string Report, string Integrity, string Provenance)
    {
        public IReadOnlyList<ProofViolationData> Violations()
        {
            return ProofDocumentsValidator.ReplayRun(Parse(Certificate), Parse(Report), Parse(Integrity), Parse(Provenance));
        }
    }

    #endregion
}
