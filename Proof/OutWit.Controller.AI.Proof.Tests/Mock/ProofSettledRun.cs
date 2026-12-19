using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Tests.Documents;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The four documents of a settled run as a lab has them: read from their blobs, each held to its JSON Schema and all
/// of them to each other, before a test reads a word of them.
/// </summary>
internal sealed class ProofSettledRun
{
    #region Constructors

    private ProofSettledRun(IReadOnlyDictionary<string, byte[]> images)
    {
        Images = images;
        Rows = [.. Text(ProofRunDocuments.RESULTS).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(ProofDocumentRun.Parse)];
        Report = ProofDocumentRun.Parse(Text(ProofRunDocuments.REPORT));
        Integrity = ProofDocumentRun.Parse(Text(ProofRunDocuments.INTEGRITY));
        Provenance = ProofDocumentRun.Parse(Text(ProofRunDocuments.PROVENANCE));
    }

    #endregion

    #region Functions

    /// <summary>Reads the documents of a settled run.</summary>
    /// <param name="run">Its ledger.</param>
    /// <param name="blobs">The blobs.</param>
    /// <returns>The documents.</returns>
    public static async Task<ProofSettledRun> ReadAsync(Guid run, ProofTestBlobService blobs)
    {
        var ledger = await ProofLedger.OpenAsync(run, blobs);
        return Of(ProofRunDocuments.ALL.ToDictionary(word => word, word => File.ReadAllBytes(blobs.PathOf(ledger.Document(word).BlobId))));
    }

    /// <summary>Reads the documents a job of <c>ProofRun</c> gave.</summary>
    /// <param name="variables">The job's variables.</param>
    /// <param name="blobs">The blobs.</param>
    /// <returns>The documents.</returns>
    public static ProofSettledRun Of(IWitVariablesCollection variables, ProofTestBlobService blobs)
    {
        return Of(ProofRunDocuments.ALL.ToDictionary(word => word, word => File.ReadAllBytes(blobs.PathOf((Guid)variables[word].Value!))));
    }

    /// <summary>Reads the documents by their words.</summary>
    /// <param name="images">Their bytes.</param>
    /// <returns>The documents.</returns>
    public static ProofSettledRun Of(IReadOnlyDictionary<string, byte[]> images)
    {
        var run = new ProofSettledRun(images);
        Assert.Multiple(() =>
        {
            var results = ProofDocumentRun.Schema(ProofDocumentWords.RESULTS);
            Assert.That(run.Rows.Where(row => !results.IsValid(row)).Take(3).Select(row => row.GetRawText()), Is.Empty, "the results' schema");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.REPORT).IsValid(run.Report), Is.True, "the report's schema");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.INTEGRITY).IsValid(run.Integrity), Is.True, "the integrity document's schema");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.PROVENANCE).IsValid(run.Provenance), Is.True, "the provenance's schema");
            Assert.That(ProofDocumentsValidator.CheckRun(run.Rows, run.Report, run.Integrity, run.Provenance).Select(violation => violation.Detail), Is.Empty, "the documents hold together");
        });
        return run;
    }

    /// <summary>A document's text.</summary>
    /// <param name="word">Its word.</param>
    /// <returns>The text.</returns>
    public string Text(string word)
    {
        return Encoding.UTF8.GetString(Images[word]);
    }

    /// <summary>
    /// What a row says, short: its status with its code, its verdict with how the program ended, what settled it and
    /// on how many answers, its confirmation, what it counts as, and its assurance.
    /// </summary>
    /// <param name="index">The row.</param>
    /// <returns>The words.</returns>
    public string Row(int index)
    {
        var row = Rows[index];
        var code = Word(row, "code");
        var confirmation = row.GetProperty("confirmation");
        var refused = Word(confirmation, "code");
        return string.Join(' ', new[]
        {
            Word(row, "status") + (code.Length > 0 ? $":{code}" : ""),
            Word(row, "execution") is "completed" or "none" ? Word(row, "verdict") : $"{Word(row, "verdict")}:{Word(row, "execution")}",
            $"{(Word(row, "settled_by") is { Length: > 0 } by ? by : "-")}/{row.GetProperty("copies").GetInt32()}",
            Word(confirmation, "result") + (refused.Length > 0 ? $":{refused}" : ""),
            Word(row, "counted"),
            Word(row, "assurance")
        });
    }

    /// <summary>A number of the integrity document's summary.</summary>
    /// <param name="name">The member.</param>
    /// <returns>The number.</returns>
    public int Summary(string name)
    {
        return Integrity.GetProperty("summary").GetProperty(name).GetInt32();
    }

    /// <summary>A member of the integrity document's summary that counts by words.</summary>
    /// <param name="name">The member.</param>
    /// <returns>The words with their counts, those of 0 left out.</returns>
    public IReadOnlyList<string> Counts(string name)
    {
        return [.. Integrity.GetProperty("summary").GetProperty(name).EnumerateObject().Where(count => count.Value.GetInt32() > 0).Select(count => $"{count.Name} {count.Value.GetInt32()}")];
    }

    #endregion

    #region Tools

    private static string Word(JsonElement element, string name)
    {
        return element.GetProperty(name).GetString()!;
    }

    #endregion

    #region Properties

    /// <summary>The bytes of every document.</summary>
    public IReadOnlyDictionary<string, byte[]> Images { get; }

    /// <summary>The rows of the results.</summary>
    public IReadOnlyList<JsonElement> Rows { get; }

    /// <summary>The report.</summary>
    public JsonElement Report { get; }

    /// <summary>The integrity document.</summary>
    public JsonElement Integrity { get; }

    /// <summary>The provenance.</summary>
    public JsonElement Provenance { get; }

    /// <summary>The alarms the integrity document raises.</summary>
    public IReadOnlyList<string> Alarms => [.. Integrity.GetProperty("alarms").EnumerateArray().Select(alarm => alarm.GetString()!)];

    /// <summary>The disputes it lists, short: the row, the cause, the outcome, the answers.</summary>
    public IReadOnlyList<string> Disputes =>
    [
        .. Integrity.GetProperty("disputes").EnumerateArray().Select(dispute =>
            $"{dispute.GetProperty("index").GetInt32()} {Word(dispute, "cause")} {Word(dispute, "outcome")} {dispute.GetProperty("copies").GetInt32()}")
    ];

    #endregion
}
