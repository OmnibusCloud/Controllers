using System.Text.Json;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// Holds the documents of one run to what a JSON Schema cannot say: that they agree with each other, as the
/// controller writes them from one ledger. <c>samples.jsonl</c> is one line a frame of the range, each <c>ok</c>
/// in a shard or left out with its word; the report, <c>dataset.json</c>, the integrity document and the
/// provenance count what it lists; the shards are positional, in the frames' order, within 256 MiB, and hold
/// the frames that name them; the alarms follow from the counts; the disputes are the ones the counts name, a
/// dispute's frames beyond the tolerance are frames that differ, and the recheck round says why it ran; the
/// provenance names the range, the options and, when they are known, the inputs. The documents are read as
/// they are: a member that is missing or of another kind breaks the rule that reads it, never with an
/// exception. A document of another name than this model writes (one of Vision 1.0.0's, <c>/1</c>, among them) is
/// said to be one, and no other rule is held. Each violation names its rule by a fixed word. What needs the files of a run's folder (a shard's
/// COCO file and its sums, its archive) is the caller's: the host's writers, <c>vision-live</c> and a lab
/// share these rules.
/// </summary>
public static class VisionDocumentsValidator
{
    #region Constants

    /// <summary>The largest images archive of a shard: 256 MiB.</summary>
    public const long MAX_SHARD_BYTES = 256L * 1024 * 1024;

    /// <summary>A document's <c>schema</c> is not the name this model writes it under.</summary>
    public const string SCHEMA = "schema";

    /// <summary><c>samples.jsonl</c> is not every frame of the range once, in order.</summary>
    public const string SAMPLES_RANGE = "samples_range";

    /// <summary>A line is neither <c>ok</c> in a shard nor left out with its word.</summary>
    public const string SAMPLES_WORD = "samples_word";

    /// <summary>The report counts other frames than <c>samples.jsonl</c> lists.</summary>
    public const string REPORT_TOTAL = "report_total";

    /// <summary>The report's frames by status are not <c>samples.jsonl</c>'s.</summary>
    public const string REPORT_BY_STATUS = "report_by_status";

    /// <summary>The report's frames by assurance are not those of <c>samples.jsonl</c>'s <c>ok</c> frames.</summary>
    public const string REPORT_BY_ASSURANCE = "report_by_assurance";

    /// <summary>The report's frames without objects are not <c>samples.jsonl</c>'s.</summary>
    public const string REPORT_WITHOUT_OBJECTS = "report_without_objects";

    /// <summary>The report's structural failures by word are not <c>samples.jsonl</c>'s.</summary>
    public const string REPORT_STRUCTURAL = "report_structural";

    /// <summary>The report's shards (count, image bytes) are not <c>dataset.json</c>'s.</summary>
    public const string REPORT_SHARDS = "report_shards";

    /// <summary>An alarm is missing that the counts call for, or one is raised that they do not.</summary>
    public const string REPORT_ALARMS = "report_alarms";

    /// <summary><c>dataset.json</c>'s images are not <c>samples.jsonl</c>'s <c>ok</c> frames, or not its shards' sum.</summary>
    public const string DATASET_IMAGES = "dataset_images";

    /// <summary><c>dataset.json</c>'s frames left out are not <c>samples.jsonl</c>'s.</summary>
    public const string DATASET_EXCLUDED = "dataset_excluded";

    /// <summary><c>dataset.json</c>'s assurance is not the report's.</summary>
    public const string DATASET_ASSURANCE = "dataset_assurance";

    /// <summary><c>dataset.json</c> and the report name different datasets.</summary>
    public const string DATASET_NAME = "dataset_name";

    /// <summary>A shard's name is not positional, or its files are not named after it.</summary>
    public const string SHARD_NAMES = "shard_names";

    /// <summary>The shards do not follow the frames' order.</summary>
    public const string SHARD_ORDER = "shard_order";

    /// <summary>A shard does not hold the frames <c>samples.jsonl</c> names it for, or a line names a shard there is not.</summary>
    public const string SHARD_FRAMES = "shard_frames";

    /// <summary>A shard's archive is over 256 MiB.</summary>
    public const string SHARD_SIZE = "shard_size";

    /// <summary>The integrity document's sampling is not the report's.</summary>
    public const string INTEGRITY_SAMPLING = "integrity_sampling";

    /// <summary>The integrity document's counts of disputes are not its list's.</summary>
    public const string INTEGRITY_DISPUTES = "integrity_disputes";

    /// <summary>A dispute lists a frame beyond the tolerance whose digests do not differ.</summary>
    public const string INTEGRITY_FRAMES_BEYOND = "integrity_frames_beyond";

    /// <summary>The recheck round does not say why it ran, ran without a dispute, or did not run where a lie left chunks on one copy.</summary>
    public const string INTEGRITY_RECHECK = "integrity_recheck";

    /// <summary>The frames disputed in <c>samples.jsonl</c> are not the frames of the disputes that stand.</summary>
    public const string INTEGRITY_DISPUTED = "integrity_disputed";

    /// <summary>The integrity document counts chunks without a result, and <c>samples.jsonl</c> no frame.</summary>
    public const string INTEGRITY_NO_RESULT = "integrity_no_result";

    /// <summary>A binding is named for a run whose results are counted neither bound nor unbound.</summary>
    public const string INTEGRITY_BINDING = "integrity_binding";

    /// <summary>The provenance's frames are not <c>dataset.json</c>'s.</summary>
    public const string PROVENANCE_FRAMES = "provenance_frames";

    /// <summary>The provenance's options are not the report's, or its Render options' resolution is not the run's.</summary>
    public const string PROVENANCE_OPTIONS = "provenance_options";

    /// <summary>The provenance's template is not the one the run was given.</summary>
    public const string PROVENANCE_TEMPLATE = "provenance_template";

    /// <summary>The provenance's manifest is not the one the run was given.</summary>
    public const string PROVENANCE_MANIFEST = "provenance_manifest";

    /// <summary>Every rule's word, in the order the rules run.</summary>
    public static readonly IReadOnlyList<string> RULES =
    [
        SCHEMA, SAMPLES_RANGE, SAMPLES_WORD, REPORT_TOTAL, REPORT_BY_STATUS, REPORT_BY_ASSURANCE, REPORT_WITHOUT_OBJECTS, REPORT_STRUCTURAL, REPORT_SHARDS,
        DATASET_IMAGES, DATASET_EXCLUDED, DATASET_ASSURANCE, DATASET_NAME, SHARD_NAMES, SHARD_ORDER, SHARD_FRAMES, SHARD_SIZE, REPORT_ALARMS,
        INTEGRITY_SAMPLING, INTEGRITY_DISPUTES, INTEGRITY_FRAMES_BEYOND, INTEGRITY_RECHECK, INTEGRITY_DISPUTED, INTEGRITY_NO_RESULT, INTEGRITY_BINDING,
        PROVENANCE_FRAMES, PROVENANCE_OPTIONS, PROVENANCE_TEMPLATE, PROVENANCE_MANIFEST
    ];

    #endregion

    #region Functions

    /// <summary>Holds the documents of a run to each other.</summary>
    /// <param name="dataset"><c>dataset.json</c>.</param>
    /// <param name="samples">The lines of <c>samples.jsonl</c>, in their order.</param>
    /// <param name="report">The report.</param>
    /// <param name="integrity">The integrity document.</param>
    /// <param name="provenance">The provenance.</param>
    /// <param name="templateSha256">The SHA-256 of the template the run was given; null when not known.</param>
    /// <param name="manifestSha256">The SHA-256 of the manifest the run was given; null when not known.</param>
    /// <returns>The violations, in the order the rules found them; none when the documents agree.</returns>
    /// <exception cref="ArgumentNullException">There are no lines.</exception>
    public static IReadOnlyList<VisionViolationData> Check(JsonElement dataset, IEnumerable<JsonElement> samples, JsonElement report, JsonElement integrity,
        JsonElement provenance, string? templateSha256 = null, string? manifestSha256 = null)
    {
        ArgumentNullException.ThrowIfNull(samples);

        var rules = new VisionDocumentsValidatorRules(dataset, [.. samples.Select(VisionDocumentsValidatorSample.Of)]);
        if (!rules.Names(report, integrity, provenance))
            return rules.Found;

        rules.Samples();
        rules.Report(report);
        rules.Dataset(report);
        rules.Shards(report);
        rules.Integrity(report, integrity);
        rules.Provenance(provenance, report, templateSha256, manifestSha256);
        return rules.Found;
    }

    /// <summary>Whether a name is a shard's: <c>shard-</c> and five digits.</summary>
    /// <param name="name">The name.</param>
    /// <returns>True when it is.</returns>
    public static bool IsShardName(string name)
    {
        return name.Length == 11 && name.StartsWith("shard-", StringComparison.Ordinal) && name[6..].All(char.IsAsciiDigit);
    }

    #endregion
}
