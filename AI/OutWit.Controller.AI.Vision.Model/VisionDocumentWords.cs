using System.Globalization;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// The names of Vision's documents and of the files of a dataset. Every document names its format in
/// <c>schema</c>; under one name nothing is added, removed or renamed, and no word is added to a list: a
/// document that changes any of them is written under the next name. The controller writes one name of each
/// document (<see cref="SCHEMAS"/>). Shard names are positional (the chunk's index in the plan), never
/// derived from anything of a machine.
/// </summary>
public static class VisionDocumentWords
{
    #region Constants

    /// <summary>The manifest a template ships with: its classes.</summary>
    public const string MANIFEST = "vision-manifest/1";

    /// <summary>The dataset's index: its shards and their files.</summary>
    public const string DATASET = "vision-dataset/1";

    /// <summary>One JSON line a frame of the range.</summary>
    public const string SAMPLES = "vision-samples/1";

    /// <summary>The run's counts and distributions.</summary>
    public const string REPORT = "vision-report/1";

    /// <summary>What the host did with what the nodes returned, in counts.</summary>
    public const string INTEGRITY = "vision-integrity/2";

    /// <summary>Versions, digests and the options as resolved.</summary>
    public const string PROVENANCE = "vision-provenance/2";

    /// <summary>What the controller can do, without a run.</summary>
    public const string CAPABILITIES = "vision-capabilities/2";

    /// <summary>The dataset's index file.</summary>
    public const string DATASET_FILE = "dataset.json";

    /// <summary>The samples file.</summary>
    public const string SAMPLES_FILE = "samples.jsonl";

    /// <summary>The report file.</summary>
    public const string REPORT_FILE = "report.json";

    /// <summary>The integrity file.</summary>
    public const string INTEGRITY_FILE = "integrity.json";

    /// <summary>The provenance file.</summary>
    public const string PROVENANCE_FILE = "provenance.json";

    /// <summary>The one render engine of v1.</summary>
    public const string ENGINE_CYCLES = "cycles";

    /// <summary>The EXR reader <c>Render.FrameBatch.Annotated</c> runs on the node, as its results name it.</summary>
    public const string READER = "TinyEXR.NET 1.3.0";

    /// <summary>The version COCO's <c>info</c> gives the dataset.</summary>
    public const string COCO_VERSION = "1";

    /// <summary>Every document Vision writes, in the order the provenance lists them.</summary>
    public static readonly IReadOnlyList<string> SCHEMAS = [DATASET, SAMPLES, REPORT, INTEGRITY, PROVENANCE, CAPABILITIES];

    /// <summary>
    /// The names Vision 1.0.0 wrote and 1.0.1 writes no more: the integrity document had no recheck round, no
    /// reason of a fan-out and no frames beyond the tolerance, the capabilities none of their words, and the
    /// provenance lists the documents' names. Nothing here reads them: a reader that meets one says so.
    /// </summary>
    public static readonly IReadOnlyList<string> PREVIOUS_SCHEMAS = ["vision-integrity/1", "vision-provenance/1", "vision-capabilities/1"];

    /// <summary>Every engine Vision renders with.</summary>
    public static readonly IReadOnlyList<string> ENGINES = [ENGINE_CYCLES];

    #endregion

    #region Functions

    /// <summary>
    /// A shard's name: <c>shard-</c> and the chunk's index in five digits (or more).
    /// </summary>
    /// <param name="chunk">The chunk's index, from 0.</param>
    /// <returns>The name.</returns>
    public static string ShardName(int chunk)
    {
        return "shard-" + chunk.ToString("D5", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The file of a shard's images.
    /// </summary>
    /// <param name="shard">The shard's name.</param>
    /// <returns>The file name.</returns>
    public static string ImagesFile(string shard)
    {
        return shard + ".zip";
    }

    /// <summary>
    /// The COCO file of a shard.
    /// </summary>
    /// <param name="shard">The shard's name.</param>
    /// <returns>The file name.</returns>
    public static string AnnotationsFile(string shard)
    {
        return shard + ".json";
    }

    #endregion
}
