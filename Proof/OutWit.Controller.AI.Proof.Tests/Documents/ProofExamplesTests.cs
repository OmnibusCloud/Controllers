using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The examples a lab reads under the controller's <c>docs/examples/</c>, written by the code: the
/// item set of a small check run, its preflight, its results (an accepted, confirmed row and a refused one
/// among them) and its report, the PFR kit's certificate in short, and the check profile. Each file is what
/// the writers write from the model's data (a document indented for reading, the JSON lines as they
/// are), each is taken by its schema, and the documents of each run agree. Set the environment
/// variable <c>WITAI_PROOF_WRITE_EXAMPLES</c> to write the files from the code on purpose.
/// </summary>
[TestFixture]
public sealed class ProofExamplesTests
{
    #region Constants

    /// <summary>Set to anything to have the examples written from the code.</summary>
    private const string WRITE_VARIABLE = "WITAI_PROOF_WRITE_EXAMPLES";

    private const string FOLDER = "Proof/OutWit.Controller.AI.Proof/docs/examples";

    private static readonly JsonWriterOptions INDENTED = new() { Indented = true, NewLine = "\n" };

    /// <summary>For a document of sentences: quotes as they are.</summary>
    private static readonly JsonWriterOptions SENTENCES = INDENTED with { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    #endregion

    #region Example Tests

    [TestCase("items.jsonl")]
    [TestCase("preflight-check.json")]
    [TestCase("results.jsonl")]
    [TestCase("report-check.json")]
    [TestCase("certificate-pfr.json")]
    [TestCase("profile.json")]
    public void AnExampleIsWhatTheWritersWriteTest(string file)
    {
        var path = Path.Combine(ProofTestPaths.SolutionRoot(), FOLDER, file);
        var expected = Example(file);
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(WRITE_VARIABLE)))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, expected, new UTF8Encoding(false));
        }

        Assert.That(File.Exists(path), Is.True, $"{FOLDER}/{file} is missing: run the tests with {WRITE_VARIABLE} set");
        Assert.That(File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal), Is.EqualTo(expected), $"{FOLDER}/{file} is not what the writers write");
    }

    [Test]
    public void TheExamplesAreTakenByTheirSchemasTest()
    {
        var items = ProofDocumentRun.InputSchema("proof-items.schema.json");
        var results = ProofDocumentRun.Schema(ProofDocumentWords.RESULTS);

        Assert.Multiple(() =>
        {
            foreach (var line in Lines(Example("items.jsonl")))
                Assert.That(items.IsValid(ProofDocumentRun.Parse(line)), Is.True, line);

            foreach (var line in Lines(Example("results.jsonl")))
                Assert.That(results.IsValid(ProofDocumentRun.Parse(line)), Is.True, line);

            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.REPORT).IsValid(ProofDocumentRun.Parse(Example("report-check.json"))), Is.True, "report-check.json");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.CERTIFICATE).IsValid(ProofDocumentRun.Parse(Example("certificate-pfr.json"))), Is.True, "certificate-pfr.json");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.PROFILE).IsValid(ProofDocumentRun.Parse(Example("profile.json"))), Is.True, "profile.json");
        });
    }

    [Test]
    public void TheExamplesRunsAgreeTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Check().Violations(), Is.Empty, "the check run");
            Assert.That((Preflight().Rows, Preflight().Refused), Is.EqualTo((Check().Rows.Count, Check().Rows.Count(row => row.GetProperty("status").GetString() == ProofRunWords.REFUSED))),
                "the preflight and the results of one set");
            Assert.That(ProofCertificateWriterTests.Replay(ProofReplaySamples.State()).Violations(), Is.Empty, "the replay");
        });
    }

    #endregion

    #region Tools

    /// <summary>The preflight of the example set under the example run's options, as the controller makes it.</summary>
    internal static ProofCheckPreflightData Preflight()
    {
        var path = Path.Combine(Path.GetTempPath(), $"proof-example-{Guid.NewGuid():N}.jsonl");
        File.WriteAllText(path, Example("items.jsonl"), new UTF8Encoding(false));
        try
        {
            return ProofPreflightReport.Of(path, ProofDocumentSamples.CheckOptions());
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string Example(string file)
    {
        return file switch
        {
            "items.jsonl" => string.Concat(ProofDocumentSamples.ItemLines().Select(line => line + "\n")),
            "preflight-check.json" => Indented(ProofJobDocumentsTests.ValueDocument(Preflight()), SENTENCES),
            "results.jsonl" => string.Concat(Check().Results.Select(line => line + "\n")),
            "report-check.json" => Indented(Check().Report),
            "certificate-pfr.json" => Indented(ProofCertificateWriterTests.Replay(ProofReplaySamples.State()).Certificate),
            "profile.json" => Indented(ProofDocumentRun.Text(stream => ProofProfileWriter.Write(stream, ProofDocumentSamples.CheckProfile()))),
            _ => throw new ArgumentOutOfRangeException(nameof(file), file, "no such example")
        };
    }

    private static ProofDocumentRun.CheckDocuments Check()
    {
        return ProofDocumentRun.Check(ProofDocumentSamples.CheckRows(), ProofDocumentSamples.CheckProvenance(), ProofDocumentSamples.CheckLedger(),
            ProofDocumentSamples.CheckOptions(), ProofDocumentSamples.CheckProfile());
    }

    /// <summary>A compact document as a lab reads it: the same values, indented, with a line feed at its end.</summary>
    private static string Indented(string json, JsonWriterOptions? options = null)
    {
        using var document = JsonDocument.Parse(json);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, options ?? INDENTED))
            document.WriteTo(writer);

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static IEnumerable<string> Lines(string text)
    {
        return text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    #endregion
}
