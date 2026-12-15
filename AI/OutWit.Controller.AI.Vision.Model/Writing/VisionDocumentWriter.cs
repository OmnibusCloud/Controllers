using System.Text.Encodings.Web;
using System.Text.Json;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// Writes Vision's documents as their schemas under <c>docs/</c> say: one JSON object a document,
/// compact, UTF-8, its members in one fixed order, a count by word naming every word of its list, a
/// member that does not apply written null; <c>samples.jsonl</c> a line a frame, each ended by a line
/// feed. The same document gives the same bytes on every platform.
/// </summary>
public static class VisionDocumentWriter
{
    #region Constants

    /// <summary>How every document is written: compact, and only what JSON must escape escaped.</summary>
    public static readonly JsonWriterOptions JSON = new() { Indented = false, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    #endregion

    #region Functions

    /// <summary>Writes <c>dataset.json</c> (<c>vision-dataset/1</c>).</summary>
    /// <param name="dataset">The document.</param>
    /// <returns>Its bytes.</returns>
    public static byte[] Dataset(VisionDatasetData dataset)
    {
        return Write(json =>
        {
            json.WriteString("schema", VisionDocumentWords.DATASET);
            json.WriteString("name", dataset.Name);
            WriteFrames(json, dataset.FirstFrame, dataset.LastFrame);
            json.WriteNumber("images", dataset.Images);
            json.WriteNumber("annotations", dataset.Annotations);
            json.WriteNumber("categories", dataset.Categories);
            json.WriteStartArray("shards");
            foreach (var shard in dataset.Shards)
            {
                json.WriteStartObject();
                json.WriteString("name", shard.Name);
                json.WriteNumber("first_frame", shard.FirstFrame);
                json.WriteNumber("last_frame", shard.LastFrame);
                json.WriteNumber("images", shard.Images);
                json.WriteString("images_file", shard.ImagesFile);
                json.WriteString("images_sha256", shard.ImagesSha256);
                json.WriteNumber("images_bytes", shard.ImagesBytes);
                json.WriteString("annotations_file", shard.AnnotationsFile);
                json.WriteString("annotations_sha256", shard.AnnotationsSha256);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            WriteCounts(json, "excluded", dataset.Excluded);
            WriteCounts(json, "assurance", dataset.Assurance);
        });
    }

    /// <summary>Writes <c>samples.jsonl</c> (<c>vision-samples/1</c>): a line a frame, each ended by a line feed.</summary>
    /// <param name="samples">The lines, in frame order.</param>
    /// <param name="output">Where.</param>
    public static void Samples(IEnumerable<VisionSampleData> samples, Stream output)
    {
        foreach (var sample in samples)
        {
            output.Write(Write(json =>
            {
                json.WriteNumber("frame", sample.Frame);
                json.WriteString("status", sample.Status);
                WriteText(json, "structural", sample.Structural);
                WriteText(json, "shard", sample.Shard);
                if (sample.Objects is { } objects)
                    json.WriteNumber("objects", objects);
                else
                    json.WriteNull("objects");
                WriteText(json, "assurance", sample.Assurance);
                WriteText(json, "label_digest", sample.LabelDigest);
            }));
            output.WriteByte((byte)'\n');
        }
    }

    /// <summary>Writes <c>samples.jsonl</c> (<c>vision-samples/1</c>) into memory.</summary>
    /// <param name="samples">The lines, in frame order.</param>
    /// <returns>Its bytes.</returns>
    public static byte[] Samples(IEnumerable<VisionSampleData> samples)
    {
        using var buffer = new MemoryStream();
        Samples(samples, buffer);
        return buffer.ToArray();
    }

    /// <summary>Writes the report (<c>vision-report/1</c>).</summary>
    /// <param name="report">The document.</param>
    /// <returns>Its bytes.</returns>
    public static byte[] Report(VisionReportData report)
    {
        return Write(json =>
        {
            json.WriteString("schema", VisionDocumentWords.REPORT);
            json.WriteString("name", report.Name);
            json.WriteStartObject("frames");
            json.WriteNumber("total", report.Frames);
            WriteCounts(json, "by_status", report.ByStatus);
            WriteCounts(json, "by_assurance", report.ByAssurance);
            json.WriteNumber("without_objects", report.WithoutObjects);
            json.WriteEndObject();

            json.WriteStartArray("categories");
            foreach (var category in report.Categories)
            {
                json.WriteStartObject();
                json.WriteNumber("id", category.Id);
                json.WriteString("name", category.Name);
                json.WriteNumber("instances", category.Instances);
                json.WriteNumber("frames", category.Frames);
                json.WriteNumber("pixels", category.Pixels);
                json.WriteStartObject("area");
                WriteNumber(json, "median", category.AreaMedian);
                WriteNumber(json, "p5", category.AreaP5);
                WriteNumber(json, "p95", category.AreaP95);
                json.WriteEndObject();
                json.WriteNumber("frames_dominant", category.FramesDominant);
                json.WriteNumber("frames_without", category.FramesWithout);
                json.WriteNumber("share_without", category.ShareWithout);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            WriteCounts(json, "structural_by_word", report.StructuralByWord);
            json.WriteStartObject("shards");
            json.WriteNumber("count", report.Shards);
            json.WriteStartObject("image_bytes");
            WriteNumber(json, "min", report.ShardBytesMin);
            WriteNumber(json, "median", report.ShardBytesMedian);
            WriteNumber(json, "max", report.ShardBytesMax);
            json.WriteEndObject();
            json.WriteEndObject();
            WriteOptions(json, "options", report.Options);
            json.WriteStartObject("sampling");
            json.WriteNumber("rate", report.SamplingRate);
            json.WriteString("state", report.Sampling);
            json.WriteEndObject();
            json.WriteStartArray("alarms");
            foreach (var alarm in report.Alarms)
                json.WriteStringValue(alarm);
            json.WriteEndArray();
        });
    }

    /// <summary>Writes the integrity document (<c>vision-integrity/2</c>).</summary>
    /// <param name="integrity">The document.</param>
    /// <returns>Its bytes.</returns>
    public static byte[] Integrity(VisionIntegrityData integrity)
    {
        return Write(json =>
        {
            json.WriteString("schema", VisionDocumentWords.INTEGRITY);
            json.WriteStartObject("summary");
            json.WriteNumber("chunks", integrity.Chunks);
            json.WriteNumber("copies_made", integrity.CopiesMade);
            json.WriteNumber("compared", integrity.Compared);
            json.WriteNumber("agreements", integrity.Agreements);
            json.WriteNumber("agreements_within_tolerance", integrity.AgreementsWithinTolerance);
            json.WriteNumber("disagreements", integrity.Disagreements);
            json.WriteNumber("one_copy", integrity.OneCopy);
            json.WriteNumber("disputes", integrity.DisputeCauses.Sum(count => count.Count));
            json.WriteNumber("disputes_resolved", Count(integrity.DisputeOutcomes, VisionRunWords.RESOLVED));
            json.WriteNumber("disputed", integrity.DisputeOutcomes.Where(count => VisionRunWords.DISPUTES_STANDING.Contains(count.Name)).Sum(count => count.Count));
            WriteCounts(json, "dispute_causes", integrity.DisputeCauses);
            WriteCounts(json, "dispute_outcomes", integrity.DisputeOutcomes);
            json.WriteNumber("lies", integrity.Lies);
            json.WriteNumber("chunks_with_lies", integrity.ChunksWithLies);
            WriteCounts(json, "structural_by_word", integrity.StructuralByWord);
            json.WriteNumber("repairs", integrity.RepairsByReason.Sum(count => count.Count));
            WriteCounts(json, "repairs_by_reason", integrity.RepairsByReason);
            json.WriteNumber("no_result", integrity.NoResult);
            json.WriteNumber("rejected_results", integrity.Rejected.Sum(count => count.Count));
            WriteCounts(json, "rejected", integrity.Rejected);
            json.WriteNumber("node_faults", integrity.NodeFaults.Sum(count => count.Count));
            WriteCounts(json, "node_faults_by_code", integrity.NodeFaults);
            json.WriteNumber("sampling_rate", integrity.SamplingRate);
            json.WriteString("sampling", integrity.Sampling);
            json.WriteString("binding", integrity.Binding);
            json.WriteNumber("results_bound", integrity.ResultsBound);
            json.WriteNumber("results_unbound", integrity.ResultsUnbound);
            json.WriteEndObject();

            json.WriteStartArray("fan_outs");
            foreach (var fanOut in integrity.FanOuts)
            {
                json.WriteStartObject();
                json.WriteString("round", fanOut.Round);
                json.WriteNumber("chunks", fanOut.Chunks);
                json.WriteNumber("copies", fanOut.Copies);
                json.WriteNumber("selected", fanOut.Selected);
                json.WriteNumber("complete", fanOut.Complete);
                json.WriteNumber("unanswered", fanOut.Unanswered);
                WriteText(json, "reason", fanOut.Reason);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("disputes");
            foreach (var dispute in integrity.Disputes)
            {
                json.WriteStartObject();
                json.WriteNumber("chunk", dispute.Chunk);
                json.WriteNumber("first_frame", dispute.FirstFrame);
                json.WriteNumber("last_frame", dispute.LastFrame);
                json.WriteString("cause", dispute.Cause);
                json.WriteStartArray("frames_that_differ");
                foreach (var frame in dispute.FramesThatDiffer)
                    json.WriteNumberValue(frame);
                json.WriteEndArray();
                json.WriteStartArray("frames_beyond_tolerance");
                foreach (var frame in dispute.FramesBeyondTolerance)
                    json.WriteNumberValue(frame);
                json.WriteEndArray();
                json.WriteNumber("first_copies", dispute.FirstCopies);
                json.WriteNumber("copies", dispute.Copies);
                json.WriteNumber("agreeing", dispute.Agreeing);
                json.WriteString("outcome", dispute.Outcome);
                json.WriteEndObject();
            }

            json.WriteEndArray();
        });
    }

    /// <summary>Writes the provenance (<c>vision-provenance/2</c>).</summary>
    /// <param name="provenance">The document.</param>
    /// <returns>Its bytes.</returns>
    public static byte[] Provenance(VisionProvenanceData provenance)
    {
        return Write(json =>
        {
            json.WriteString("schema", VisionDocumentWords.PROVENANCE);
            json.WriteStartObject("versions");
            json.WriteString("vision", provenance.Versions.Vision);
            json.WriteString("vision_model", provenance.Versions.VisionModel);
            json.WriteString("render", provenance.Versions.Render);
            json.WriteString("render_model", provenance.Versions.RenderModel);
            json.WriteString("grid", provenance.Versions.Grid);
            json.WriteEndObject();
            json.WriteStartObject("blender");
            WriteTexts(json, "versions", provenance.BlenderVersions);
            json.WriteString("asset_release", provenance.Versions.BlenderAssetRelease);
            json.WriteEndObject();
            WriteTexts(json, "readers", provenance.Readers);
            json.WriteString("template_sha256", provenance.TemplateSha256);
            json.WriteString("manifest_sha256", provenance.ManifestSha256);
            WriteFrames(json, provenance.FirstFrame, provenance.LastFrame);
            WriteOptions(json, "options", provenance.Options);
            WriteRenderOptions(json, "render_options", provenance.RenderOptions);
            WriteTexts(json, "schemas", provenance.Schemas);
        });
    }

    /// <summary>
    /// Writes a run's options as the job document names them (<c>vision.options@1</c>).
    /// </summary>
    /// <param name="json">The writer.</param>
    /// <param name="name">The member's name.</param>
    /// <param name="options">The options.</param>
    public static void WriteOptions(Utf8JsonWriter json, string name, VisionOptionsData options)
    {
        json.WriteStartObject(name);
        json.WriteNumber("firstFrame", options.FirstFrame);
        json.WriteNumber("lastFrame", options.LastFrame);
        json.WriteNumber("resolutionX", options.ResolutionX);
        json.WriteNumber("resolutionY", options.ResolutionY);
        json.WriteNumber("samples", options.Samples);
        json.WriteBoolean("denoise", options.Denoise);
        json.WriteNumber("samplingRate", options.SamplingRate);
        json.WriteNumber("batchSize", options.BatchSize);
        json.WriteBoolean("preview", options.Preview);
        json.WriteEndObject();
    }

    /// <summary>
    /// A document's bytes: one object, the members the action writes.
    /// </summary>
    /// <param name="members">Writes the object's members.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Write(Action<Utf8JsonWriter> members)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, JSON))
        {
            json.WriteStartObject();
            members(json);
            json.WriteEndObject();
        }

        return buffer.ToArray();
    }

    #endregion

    #region Tools

    /// <summary>
    /// The members of Render's options a run pins or sets, as Render's job document names them
    /// (<c>render.options@1</c>).
    /// </summary>
    private static void WriteRenderOptions(Utf8JsonWriter json, string name, RenderOptionsData options)
    {
        json.WriteStartObject(name);
        json.WriteString("engine", options.Engine.ToString());
        json.WriteString("format", options.Format.ToString());
        json.WriteString("colorDepth", options.ColorDepth.ToString());
        json.WriteNumber("resolutionX", options.ResolutionX);
        json.WriteNumber("resolutionY", options.ResolutionY);
        json.WriteNumber("samples", options.Samples);
        json.WriteBoolean("denoise", options.Denoise);
        json.WriteNumber("batchSize", options.BatchSize);
        json.WriteBoolean("passObjectIndex", options.PassObjectIndex);
        json.WriteEndObject();
    }

    private static void WriteFrames(Utf8JsonWriter json, int first, int last)
    {
        json.WriteStartObject("frames");
        json.WriteNumber("first", first);
        json.WriteNumber("last", last);
        json.WriteEndObject();
    }

    private static void WriteCounts(Utf8JsonWriter json, string name, IEnumerable<VisionCountData> counts)
    {
        json.WriteStartObject(name);
        foreach (var count in counts)
            json.WriteNumber(count.Name, count.Count);
        json.WriteEndObject();
    }

    private static void WriteTexts(Utf8JsonWriter json, string name, IEnumerable<string> texts)
    {
        json.WriteStartArray(name);
        foreach (var text in texts)
            json.WriteStringValue(text);
        json.WriteEndArray();
    }

    private static void WriteText(Utf8JsonWriter json, string name, string? text)
    {
        if (text == null)
            json.WriteNull(name);
        else
            json.WriteString(name, text);
    }

    private static void WriteNumber(Utf8JsonWriter json, string name, long? value)
    {
        if (value is { } number)
            json.WriteNumber(name, number);
        else
            json.WriteNull(name);
    }

    private static long Count(IEnumerable<VisionCountData> counts, string word)
    {
        return counts.Where(count => count.Name == word).Sum(count => count.Count);
    }

    #endregion
}
