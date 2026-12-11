using System.Collections;
using System.Text;
using System.Text.Json;
using MemoryPack;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// What a run of a Vision script on the rig left: its ledger, its dataset (<c>dataset.json</c> and the shards' archives
/// and COCO files) and its documents, each read from the blob the script's variable names, and what the nodes answered.
/// </summary>
internal sealed class VisionRigRun
{
    #region Constructors

    private VisionRigRun(IWitJob job, VisionRigScenario scenario)
    {
        Job = job;
        Scenario = scenario;
    }

    #endregion

    #region Functions

    /// <summary>Reads what a finished run left.</summary>
    /// <param name="job">The job.</param>
    /// <param name="blobs">The rig's blob store.</param>
    /// <param name="scenario">What the nodes did.</param>
    /// <param name="reads">What each activity that read the fan-outs logged that it read of the answers' blobs.</param>
    /// <returns>The run.</returns>
    public static VisionRigRun Read(IWitJob job, VisionTestBlobService blobs, VisionRigScenario scenario, IReadOnlyList<VisionRigReads> reads)
    {
        var run = new VisionRigRun(job, scenario)
        {
            Reads = reads,
            Ledger = MemoryPackSerializer.Deserialize<VisionLedgerData>(blobs.Read(BlobOf(job, "ledger")))!,
            Samples = blobs.Read(BlobOf(job, "samples")),
            Report = blobs.Read(BlobOf(job, "report")),
            Integrity = blobs.Read(BlobOf(job, "integrity")),
            Provenance = blobs.Read(BlobOf(job, "provenance"))
        };

        var dataset = ((IEnumerable)job.Variables["dataset"].Value!).Cast<Guid?>().Select(id => id!.Value).ToList();
        run.Dataset = blobs.Read(dataset[0]);
        for (var i = 1; i + 1 < dataset.Count; i += 2)
            run.Shards.Add((dataset[i], blobs.Read(dataset[i]), blobs.Read(dataset[i + 1])));

        return run;
    }

    /// <summary>A number of the integrity document's summary.</summary>
    /// <param name="name">The member.</param>
    /// <returns>The number.</returns>
    public long Summary(string name)
    {
        return Json(Integrity).GetProperty("summary").GetProperty(name).GetInt64();
    }

    /// <summary>A count by word of the integrity document's summary.</summary>
    /// <param name="name">The member.</param>
    /// <param name="word">The word.</param>
    /// <returns>The count.</returns>
    public long Summary(string name, string word)
    {
        return Json(Integrity).GetProperty("summary").GetProperty(name).GetProperty(word).GetInt64();
    }

    /// <summary>A text of the integrity document's summary.</summary>
    /// <param name="name">The member.</param>
    /// <returns>The text.</returns>
    public string SummaryText(string name)
    {
        return Json(Integrity).GetProperty("summary").GetProperty(name).GetString()!;
    }

    /// <summary>The report's alarms.</summary>
    /// <returns>The words.</returns>
    public List<string> Alarms()
    {
        return [.. Json(Report).GetProperty("alarms").EnumerateArray().Select(alarm => alarm.GetString()!)];
    }

    /// <summary>The lines of <c>samples.jsonl</c>.</summary>
    /// <returns>Each line.</returns>
    public List<JsonElement> SampleLines()
    {
        return [.. Encoding.UTF8.GetString(Samples).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => JsonDocument.Parse(line).RootElement.Clone())];
    }

    /// <summary>The integrity document's fan-out of a round.</summary>
    /// <param name="round">The round.</param>
    /// <returns>Its chunks, copies, selected, complete and unanswered.</returns>
    public (long Chunks, long Copies, long Selected, long Complete, long Unanswered) FanOut(string round)
    {
        var fanOut = Json(Integrity).GetProperty("fan_outs").EnumerateArray().Single(item => item.GetProperty("round").GetString() == round);
        return (fanOut.GetProperty("chunks").GetInt64(), fanOut.GetProperty("copies").GetInt64(), fanOut.GetProperty("selected").GetInt64(),
            fanOut.GetProperty("complete").GetInt64(), fanOut.GetProperty("unanswered").GetInt64());
    }

    /// <summary>The documents a run wrote, by their file names: the dataset's, each shard's COCO file, and the other four.</summary>
    /// <returns>The documents.</returns>
    public IEnumerable<(string File, byte[] Bytes)> Documents()
    {
        yield return (VisionDocumentWords.DATASET_FILE, Dataset);
        yield return (VisionDocumentWords.SAMPLES_FILE, Samples);
        yield return (VisionDocumentWords.REPORT_FILE, Report);
        yield return (VisionDocumentWords.INTEGRITY_FILE, Integrity);
        yield return (VisionDocumentWords.PROVENANCE_FILE, Provenance);

        var names = Json(Dataset).GetProperty("shards").EnumerateArray().Select(shard => shard.GetProperty("annotations_file").GetString()!).ToList();
        for (var index = 0; index < Shards.Count; index++)
            yield return (names[index], Shards[index].Coco);
    }

    /// <summary>The run's key numbers in one line, as its documents give them, for the log.</summary>
    /// <returns>The line.</returns>
    public string Describe()
    {
        var integrity = Json(Integrity).GetProperty("summary");
        var dataset = Json(Dataset);
        string Counts(JsonElement counts) => string.Join(",", counts.EnumerateObject().Where(count => count.Value.GetInt64() > 0).Select(count => $"{count.Name}={count.Value.GetInt64()}"));
        string Number(string name) => integrity.GetProperty(name).GetInt64().ToString(System.Globalization.CultureInfo.InvariantCulture);

        return $"chunks {Number("chunks")}, copies {Number("copies_made")}, compared {Number("compared")}, agreements {Number("agreements")} "
               + $"({Number("agreements_within_tolerance")} within the tolerance), disagreements {Number("disagreements")}, one_copy {Number("one_copy")}; "
               + $"disputes {Number("disputes")} [{Counts(integrity.GetProperty("dispute_causes"))}] -> [{Counts(integrity.GetProperty("dispute_outcomes"))}]; "
               + $"lies {Number("lies")} in {Number("chunks_with_lies")} chunk(s); repairs {Number("repairs")} [{Counts(integrity.GetProperty("repairs_by_reason"))}]; "
               + $"refused {Number("rejected_results")} [{Counts(integrity.GetProperty("rejected"))}]; faults {Number("node_faults")} [{Counts(integrity.GetProperty("node_faults_by_code"))}]; "
               + $"binding {integrity.GetProperty("binding").GetString()} (bound {Number("results_bound")}, unbound {Number("results_unbound")}); "
               + $"sampling {integrity.GetProperty("sampling").GetString()}; images {dataset.GetProperty("images").GetInt64()} in {Shards.Count} shard(s) "
               + $"[{Counts(dataset.GetProperty("assurance"))}], excluded [{Counts(dataset.GetProperty("excluded"))}]; alarms [{string.Join(",", Alarms())}]; "
               + $"reads [{string.Join("; ", Reads)}]";
    }

    private static Guid BlobOf(IWitJob job, string name)
    {
        return job.Variables[name].Value is Guid id ? id : throw new InvalidOperationException($"the run left no blob in '{name}'");
    }

    private static JsonElement Json(byte[] bytes)
    {
        using var document = JsonDocument.Parse(bytes);
        return document.RootElement.Clone();
    }

    #endregion

    #region Properties

    /// <summary>The job.</summary>
    public IWitJob Job { get; }

    /// <summary>What the nodes did.</summary>
    public VisionRigScenario Scenario { get; }

    /// <summary>What each activity that read the fan-outs (<c>Vision.Repairs</c>, <c>Vision.Disputes</c>, <c>Vision.Settle</c>) read of the answers' blobs.</summary>
    public IReadOnlyList<VisionRigReads> Reads { get; private init; } = [];

    /// <summary>The ledger <c>Vision.Settle</c> wrote.</summary>
    public VisionLedgerData Ledger { get; private init; } = null!;

    /// <summary><c>dataset.json</c>.</summary>
    public byte[] Dataset { get; private set; } = [];

    /// <summary>Every shard: its archive's blob and bytes, and its COCO file.</summary>
    public List<(Guid ArchiveId, byte[] Archive, byte[] Coco)> Shards { get; } = [];

    /// <summary><c>samples.jsonl</c>.</summary>
    public byte[] Samples { get; private init; } = [];

    /// <summary><c>report.json</c>.</summary>
    public byte[] Report { get; private init; } = [];

    /// <summary><c>integrity.json</c>.</summary>
    public byte[] Integrity { get; private init; } = [];

    /// <summary><c>provenance.json</c>.</summary>
    public byte[] Provenance { get; private init; } = [];

    #endregion
}
