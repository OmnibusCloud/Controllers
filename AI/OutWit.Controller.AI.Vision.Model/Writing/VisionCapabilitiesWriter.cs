using System.Text.Json;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// Writes what the controller can do, without a run (<c>vision-capabilities/1</c>): its version, the
/// engines it renders with and the EXR reader its nodes run, the ceilings and the defaults of a run, and
/// every closed list of words its documents and checks are written with. Everything but the version is
/// this package's own constants, so a form can be built from it before any run.
/// </summary>
public static class VisionCapabilitiesWriter
{
    #region Functions

    /// <summary>
    /// Writes the document.
    /// </summary>
    /// <param name="controllerVersion">The controller's version.</param>
    /// <returns>Its bytes.</returns>
    public static byte[] Write(string controllerVersion)
    {
        return VisionDocumentWriter.Write(json =>
        {
            json.WriteString("schema", VisionDocumentWords.CAPABILITIES);
            json.WriteString("controller_version", controllerVersion);
            WriteTexts(json, "engines", VisionDocumentWords.ENGINES);
            json.WriteString("reader", VisionDocumentWords.READER);

            json.WriteStartObject("ceilings");
            json.WriteNumber("frames", VisionOptionsRules.MAX_FRAMES);
            json.WriteNumber("pixels", VisionOptionsRules.MAX_PIXELS);
            json.WriteNumber("samples", VisionOptionsRules.MAX_SAMPLES);
            WriteRange(json, "batch_size", VisionOptionsRules.MIN_BATCH_SIZE, VisionOptionsRules.MAX_BATCH_SIZE);
            json.WriteStartObject("sampling_rate");
            json.WriteNumber("min", VisionOptionsRules.MIN_SAMPLING_RATE);
            json.WriteNumber("max", VisionOptionsRules.MAX_SAMPLING_RATE);
            json.WriteEndObject();
            json.WriteNumber("categories", VisionManifestReader.MAX_CATEGORIES);
            json.WriteNumber("pass_index", VisionManifestReader.MAX_PASS_INDEX);
            json.WriteNumber("objects_per_frame", VisionAnnotationsReader.MAX_OBJECTS);
            json.WriteNumber("row_bytes", VisionAnnotationsReader.MAX_ROW_BYTES);
            json.WriteNumber("annotations_bytes", VisionAnnotationsReader.MAX_BLOB_BYTES);
            json.WriteNumber("archive_bytes", VisionImageArchiveChecker.MAX_BYTES);
            json.WriteNumber("manifest_bytes", VisionManifestReader.MAX_BYTES);
            json.WriteEndObject();

            json.WriteStartObject("defaults");
            json.WriteNumber("samplingRate", VisionOptionsRules.DEFAULT_SAMPLING_RATE);
            json.WriteNumber("batchSize", VisionOptionsRules.MIN_BATCH_SIZE);
            json.WriteNumber("batchSizeLarge", VisionOptionsRules.MAX_BATCH_SIZE);
            json.WriteNumber("largeFromFrames", VisionOptionsRules.LARGE_RUN_FRAMES);
            json.WriteNumber("previewFrames", VisionOptionsRules.PREVIEW_FRAMES);
            json.WriteNumber("previewBatchSize", VisionOptionsRules.PREVIEW_BATCH_SIZE);
            json.WriteEndObject();

            json.WriteStartObject("tolerance");
            json.WriteNumber("min_pixels", VisionRowComparison.MIN_PIXELS);
            json.WriteNumber("boundary_pixels_per_pixel", VisionRowComparison.BOUNDARY_PIXELS_PER_PIXEL);
            json.WriteNumber("max_count_delta", VisionRowComparison.MAX_COUNT_DELTA);
            json.WriteNumber("max_box_delta", VisionRowComparison.MAX_BOX_DELTA);
            json.WriteEndObject();

            json.WriteStartObject("words");
            foreach (var (name, words) in Lists())
                WriteTexts(json, name, words);
            json.WriteEndObject();

            WriteTexts(json, "schemas", VisionDocumentWords.SCHEMAS);
        });
    }

    /// <summary>
    /// Every closed list of words the document names, by its member's name, in the document's order.
    /// </summary>
    /// <returns>The lists.</returns>
    public static IReadOnlyList<(string Name, IReadOnlyList<string> Words)> Lists()
    {
        return
        [
            ("statuses", VisionRunWords.STATUSES),
            ("structural", VisionRunWords.STRUCTURAL_WORDS),
            ("assurances", VisionRunWords.ASSURANCES),
            ("samplings", VisionRunWords.SAMPLINGS),
            ("bindings", VisionRunWords.BINDINGS),
            ("dispute_causes", VisionRunWords.DISPUTE_CAUSES),
            ("dispute_outcomes", VisionRunWords.DISPUTE_OUTCOMES),
            ("rejected", VisionRunWords.REJECTED),
            ("repair_reasons", VisionRunWords.REPAIR_REASONS),
            ("rounds", VisionRunWords.ROUNDS),
            ("recheck_reasons", VisionRunWords.RECHECK_REASONS),
            ("alarms", VisionRunWords.ALARMS),
            ("preflight_refusals", VisionPreflightWords.REFUSALS),
            ("preflight_warnings", VisionPreflightWords.WARNINGS),
            ("manifest", VisionManifestWords.ALL),
            ("annotations_blob", VisionAnnotationsWords.BLOB),
            ("annotations_row", VisionAnnotationsWords.ROW),
            ("archive", VisionArchiveWords.ALL),
            ("comparison", VisionRowComparison.RESULTS),
            ("row_statuses", RenderAnnotationStatus.All),
            ("node_faults", RenderAnnotatedFault.All)
        ];
    }

    #endregion

    #region Tools

    private static void WriteRange(Utf8JsonWriter json, string name, int min, int max)
    {
        json.WriteStartObject(name);
        json.WriteNumber("min", min);
        json.WriteNumber("max", max);
        json.WriteEndObject();
    }

    private static void WriteTexts(Utf8JsonWriter json, string name, IEnumerable<string> texts)
    {
        json.WriteStartArray(name);
        foreach (var text in texts)
            json.WriteStringValue(text);
        json.WriteEndArray();
    }

    #endregion
}
