using OutWit.Controller.AI.Vision.Model;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// The documents of a run of <c>VisionPreview</c> or <c>VisionDataset</c>, the files the tool saves them as, and where
/// their schemas are: in <c>docs/</c> beside the tool, copied there from the model package's own <c>docs/</c> when the
/// tool is built. The dataset is a collection: <c>dataset.json</c> first, then for every shard its images archive and its
/// COCO file, named as <c>dataset.json</c> names them.
/// </summary>
internal static class VisionLiveDocuments
{
    #region Constants

    /// <summary>The folder beside the tool that holds the schemas.</summary>
    public const string DOCS_FOLDER = "docs";

    /// <summary>The variable of the dataset: a collection of blobs.</summary>
    public const string DATASET_VARIABLE = "dataset";

    /// <summary>The file the tool writes of what it did: the script, the options, the inputs, the files it fetched.</summary>
    public const string RUN_FILE = "run.json";

    /// <summary>The file a preflight is saved as.</summary>
    public const string PREFLIGHT_FILE = "preflight.json";

    /// <summary>The schema of a COCO file.</summary>
    public const string COCO_SCHEMA = "vision-coco.schema.json";

    /// <summary><c>dataset.json</c>: the shards and the frames held and left out.</summary>
    public static readonly VisionLiveDocument DATASET = new(DATASET_VARIABLE, VisionDocumentWords.DATASET_FILE, "vision-dataset.schema.json", false, VisionDocumentWords.DATASET);

    /// <summary><c>samples.jsonl</c>: one line a frame of the range.</summary>
    public static readonly VisionLiveDocument SAMPLES = new("samples", VisionDocumentWords.SAMPLES_FILE, "vision-samples.schema.json", true, VisionDocumentWords.SAMPLES);

    /// <summary><c>report.json</c>.</summary>
    public static readonly VisionLiveDocument REPORT = new("report", VisionDocumentWords.REPORT_FILE, "vision-report.schema.json", false, VisionDocumentWords.REPORT);

    /// <summary><c>integrity.json</c>.</summary>
    public static readonly VisionLiveDocument INTEGRITY = new("integrity", VisionDocumentWords.INTEGRITY_FILE, "vision-integrity.schema.json", false, VisionDocumentWords.INTEGRITY);

    /// <summary><c>provenance.json</c>.</summary>
    public static readonly VisionLiveDocument PROVENANCE = new("provenance", VisionDocumentWords.PROVENANCE_FILE, "vision-provenance.schema.json", false, VisionDocumentWords.PROVENANCE);

    /// <summary>The documents a run hands out as single blobs, in the order they are downloaded (the dataset aside).</summary>
    public static readonly IReadOnlyList<VisionLiveDocument> SINGLE = [SAMPLES, REPORT, INTEGRITY, PROVENANCE];

    /// <summary>The five documents of a run.</summary>
    public static readonly IReadOnlyList<VisionLiveDocument> ALL = [DATASET, SAMPLES, REPORT, INTEGRITY, PROVENANCE];

    #endregion

    #region Functions

    /// <summary>
    /// Loads a schema from beside the tool.
    /// </summary>
    /// <param name="file">The schema's file.</param>
    /// <returns>The schema.</returns>
    /// <exception cref="FileNotFoundException">The schema is not beside the tool.</exception>
    /// <exception cref="InvalidDataException">The schema uses a keyword the tool does not check.</exception>
    public static VisionLiveSchema SchemaOf(string file)
    {
        var path = Path.Combine(AppContext.BaseDirectory, DOCS_FOLDER, file);
        if (!File.Exists(path))
            throw new FileNotFoundException($"the schema {file} is not beside the tool (expected in {DOCS_FOLDER}/)");

        return VisionLiveSchema.Load(path);
    }

    /// <summary>
    /// Whether a folder holds the documents of a run.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>True when one of the five is in it.</returns>
    public static bool Held(string folder)
    {
        return ALL.Any(document => File.Exists(Path.Combine(folder, document.File)));
    }

    #endregion
}
