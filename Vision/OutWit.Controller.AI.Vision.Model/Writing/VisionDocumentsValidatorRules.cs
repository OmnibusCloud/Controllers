using System.Text.Json;
using static OutWit.Controller.AI.Vision.Model.Writing.VisionDocumentsValidator;
using static OutWit.Controller.AI.Vision.Model.Writing.VisionJsonRead;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// The rules of <see cref="VisionDocumentsValidator"/> over one run's documents: <c>dataset.json</c> and the lines of
/// <c>samples.jsonl</c> read once, and each document held to them as the controller's writers write it.
/// </summary>
internal sealed class VisionDocumentsValidatorRules
{
    #region Fields

    private readonly JsonElement m_dataset;

    private readonly IReadOnlyList<VisionDocumentsValidatorSample> m_samples;

    private readonly IReadOnlyList<VisionDocumentsValidatorSample> m_ok;

    private readonly IReadOnlyList<VisionDocumentsValidatorShard> m_shards;

    #endregion

    #region Constructors

    /// <summary>Makes the rules of a run.</summary>
    /// <param name="dataset"><c>dataset.json</c>.</param>
    /// <param name="samples">The lines of <c>samples.jsonl</c>, read.</param>
    public VisionDocumentsValidatorRules(JsonElement dataset, IReadOnlyList<VisionDocumentsValidatorSample> samples)
    {
        m_dataset = dataset;
        m_samples = samples;
        m_ok = [.. samples.Where(sample => sample.Status == VisionRunWords.OK)];
        m_shards = [.. Items(dataset, "shards").Select(VisionDocumentsValidatorShard.Of)];
    }

    #endregion

    #region Functions

    /// <summary>The four documents that name their format in <c>schema</c> are the ones this model writes.</summary>
    /// <param name="report">The report.</param>
    /// <param name="integrity">The integrity document.</param>
    /// <param name="provenance">The provenance.</param>
    /// <returns>False when one is not: the other rules read members it may not have.</returns>
    public bool Names(JsonElement report, JsonElement integrity, JsonElement provenance)
    {
        Name(VisionDocumentWords.DATASET_FILE, m_dataset, VisionDocumentWords.DATASET);
        Name(VisionDocumentWords.REPORT_FILE, report, VisionDocumentWords.REPORT);
        Name(VisionDocumentWords.INTEGRITY_FILE, integrity, VisionDocumentWords.INTEGRITY);
        Name(VisionDocumentWords.PROVENANCE_FILE, provenance, VisionDocumentWords.PROVENANCE);
        return Found.Count == 0;
    }

    /// <summary><c>samples.jsonl</c>: every frame of the range once, in order, each <c>ok</c> in a shard or left out with its word.</summary>
    public void Samples()
    {
        var first = (int)Number(m_dataset, "frames", "first");
        var last = (int)Number(m_dataset, "frames", "last");
        var frames = m_samples.Select(sample => sample.Frame).ToList();
        if (last < first || !frames.SequenceEqual(Enumerable.Range(first, Math.Max(0, last - first + 1))))
            Add(SAMPLES_RANGE, $"samples.jsonl lists {frames.Count} frame(s), not every frame {first}..{last} once in order");

        foreach (var sample in m_samples)
        {
            var listed = sample.Status switch
            {
                VisionRunWords.OK => sample.Shard != null && sample.Objects != null && sample.Structural == null,
                VisionRunWords.STRUCTURAL => sample.Shard == null && VisionRunWords.STRUCTURAL_WORDS.Contains(sample.Structural ?? ""),
                VisionRunWords.DISPUTED or VisionRunWords.NO_RESULT => sample.Shard == null && sample.Structural == null,
                _ => false
            };
            if (!listed)
            {
                Add(SAMPLES_WORD, $"samples.jsonl frame {sample.Frame}: neither ok in a shard nor left out with its word");
                break;
            }
        }
    }

    /// <summary>The report counts what <c>samples.jsonl</c> lists, and its shards are <c>dataset.json</c>'s.</summary>
    /// <param name="report">The report.</param>
    public void Report(JsonElement report)
    {
        if (Number(report, "frames", "total") != m_samples.Count)
            Add(REPORT_TOTAL, $"the report counts {Number(report, "frames", "total")} frame(s), samples.jsonl lists {m_samples.Count}");

        Counts(REPORT_BY_STATUS, "the report's frames by status", At(report, "frames", "by_status"), VisionRunWords.STATUSES, m_samples.Select(sample => sample.Status));
        Counts(REPORT_BY_ASSURANCE, "the report's frames by assurance", At(report, "frames", "by_assurance"), VisionRunWords.ASSURANCES, m_ok.Select(sample => sample.Assurance));
        var empty = m_ok.Count(sample => sample.Objects == 0);
        if (Number(report, "frames", "without_objects") != empty)
            Add(REPORT_WITHOUT_OBJECTS, $"the report counts {Number(report, "frames", "without_objects")} frame(s) without objects, samples.jsonl {empty}");

        var structural = m_samples.Where(sample => sample.Status == VisionRunWords.STRUCTURAL).Select(sample => sample.Structural ?? "");
        Counts(REPORT_STRUCTURAL, "the report's structural failures by word", At(report, "structural_by_word"), VisionRunWords.STRUCTURAL_WORDS, structural);

        var bytes = m_shards.Select(shard => shard.ImagesBytes).Order().ToList();
        var stated = (Number(report, "shards", "count"), Nullable(report, "shards", "image_bytes", "min"), Nullable(report, "shards", "image_bytes", "median"),
            Nullable(report, "shards", "image_bytes", "max"));
        var given = ((long)bytes.Count, bytes.Count > 0 ? bytes[0] : (long?)null, bytes.Count > 0 ? (long?)VisionDocuments.NearestRank(bytes, 0.5) : null,
            bytes.Count > 0 ? bytes[^1] : (long?)null);
        if (stated != given)
            Add(REPORT_SHARDS, "the report's shards (count, image bytes min, median, max) are not dataset.json's");
    }

    /// <summary><c>dataset.json</c> holds the <c>ok</c> frames, leaves out the others by their word, and is the report's dataset.</summary>
    /// <param name="report">The report.</param>
    public void Dataset(JsonElement report)
    {
        if (Number(m_dataset, "images") != m_ok.Count || m_shards.Sum(shard => shard.Images) != m_ok.Count)
            Add(DATASET_IMAGES, $"dataset.json holds {Number(m_dataset, "images")} image(s) in shards of {m_shards.Sum(shard => shard.Images)}, samples.jsonl {m_ok.Count} frame(s) ok");

        foreach (var word in new[] { VisionRunWords.STRUCTURAL, VisionRunWords.DISPUTED, VisionRunWords.NO_RESULT })
        {
            var counted = m_samples.Count(sample => sample.Status == word);
            if (Number(m_dataset, "excluded", word) != counted)
                Add(DATASET_EXCLUDED, $"dataset.json leaves out {Number(m_dataset, "excluded", word)} frame(s) as {word}, samples.jsonl {counted}");
        }

        if (Raw(m_dataset, "assurance") != Raw(report, "frames", "by_assurance"))
            Add(DATASET_ASSURANCE, "dataset.json's assurance is not the report's");

        if (Text(m_dataset, "name") != Text(report, "name"))
            Add(DATASET_NAME, "dataset.json and the report name different datasets");
    }

    /// <summary>The shards: positional names, the frames' order, the frames that name them, within 256 MiB.</summary>
    /// <param name="report">The report.</param>
    public void Shards(JsonElement report)
    {
        var byShard = m_ok.GroupBy(sample => sample.Shard ?? "", StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var previous = int.MinValue;
        foreach (var shard in m_shards)
        {
            if (!IsShardName(shard.Name) || shard.ImagesFile != VisionDocumentWords.ImagesFile(shard.Name) || shard.AnnotationsFile != VisionDocumentWords.AnnotationsFile(shard.Name))
                Add(SHARD_NAMES, $"{Shown(shard.Name)}: not a positional name, or its files are not named after it");

            if (shard.FirstFrame <= previous || shard.LastFrame < shard.FirstFrame)
                Add(SHARD_ORDER, $"{Shown(shard.Name)}: the shards do not follow the frames' order");
            previous = shard.LastFrame;

            var held = byShard.GetValueOrDefault(shard.Name) ?? [];
            if (held.Count != shard.Images || held.Any(sample => sample.Frame < shard.FirstFrame || sample.Frame > shard.LastFrame))
                Add(SHARD_FRAMES, $"{Shown(shard.Name)}: holds {shard.Images} image(s) of {shard.FirstFrame}..{shard.LastFrame}, samples.jsonl names it for {held.Count} frame(s) ok, not all in its range");

            if (shard.ImagesBytes > MAX_SHARD_BYTES)
                Add(SHARD_SIZE, $"{Shown(shard.Name)}: its archive is {shard.ImagesBytes} bytes, over 256 MiB");
        }

        foreach (var name in byShard.Keys.Where(name => m_shards.All(shard => shard.Name != name)))
            Add(SHARD_FRAMES, $"samples.jsonl names a shard dataset.json does not have ({Shown(name)})");

        if (Number(report, "shards", "count") != m_shards.Count)
            Add(REPORT_SHARDS, $"the report counts {Number(report, "shards", "count")} shard(s), dataset.json {m_shards.Count}");
    }

    /// <summary>The alarms follow from the counts; the integrity document's disputes, recheck round and binding are what its counts and <c>samples.jsonl</c> say.</summary>
    /// <param name="report">The report.</param>
    /// <param name="integrity">The integrity document.</param>
    public void Integrity(JsonElement report, JsonElement integrity)
    {
        var summary = At(integrity, "summary");
        var alarms = Strings(report, "alarms").ToHashSet(StringComparer.Ordinal);
        var rate = Real(report, "options", "samplingRate");
        Alarm(alarms, VisionRunWords.ALARM_LIES, Number(summary, "lies") > 0, "integrity's lies");
        Alarm(alarms, VisionRunWords.ALARM_DISPUTED, m_samples.Any(sample => sample.Status == VisionRunWords.DISPUTED), "a frame disputed in samples.jsonl");
        Alarm(alarms, VisionRunWords.ALARM_NOT_BOUND, rate > 0 && Text(summary, "binding") != VisionRunWords.BOUND, "the binding of a run that asked for copies");
        Alarm(alarms, VisionRunWords.ALARM_SAMPLING_SHORT, rate > 0 && Text(summary, "sampling") != VisionRunWords.AS_ASKED, "the sampling of a run that asked for copies");
        var structural = m_samples.Count(sample => sample.Status == VisionRunWords.STRUCTURAL);
        Alarm(alarms, VisionRunWords.ALARM_STRUCTURAL, m_samples.Count > 0 && structural > m_samples.Count * VisionRunWords.STRUCTURAL_ALARM_SHARE, "the structural failures");

        var held = Items(report, "categories").Select(category => Number(category, "frames")).ToList();
        Alarm(alarms, VisionRunWords.ALARM_CATEGORY_ABSENT, held.Any(frames => frames == 0), "a class the report counts in no frame");
        Alarm(alarms, VisionRunWords.ALARM_CATEGORY_RARE, held.Any(frames => frames > 0 && frames < m_ok.Count * VisionRunWords.RARE_CATEGORY_SHARE), "a class the report counts in fewer than 1 % of the frames");
        var range = Number(m_dataset, "frames", "last") - Number(m_dataset, "frames", "first") + 1;
        Alarm(alarms, VisionRunWords.ALARM_COUNT_MISMATCH, Number(report, "frames", "total") != range, "the report's frames against the range");

        if (Text(summary, "sampling") != Text(report, "sampling", "state") || Real(summary, "sampling_rate") != Real(report, "sampling", "rate"))
            Add(INTEGRITY_SAMPLING, "integrity's sampling is not the report's");

        var disputes = Items(integrity, "disputes");
        Disputes(summary, disputes);
        Recheck(summary, Items(integrity, "fan_outs"), disputes.Count);

        if (Number(summary, "no_result") != 0 && m_samples.All(sample => sample.Status != VisionRunWords.NO_RESULT))
            Add(INTEGRITY_NO_RESULT, "integrity counts chunks without a result, samples.jsonl no frame");

        if (Number(summary, "results_bound") + Number(summary, "results_unbound") == 0 && Text(summary, "binding") != VisionRunWords.NONE)
            Add(INTEGRITY_BINDING, "a binding is named for a run whose results are counted neither bound nor unbound");
    }

    /// <summary>The provenance names the range and the options of the report, and the inputs the run was given when they are known.</summary>
    /// <param name="provenance">The provenance.</param>
    /// <param name="report">The report.</param>
    /// <param name="templateSha256">The SHA-256 of the template the run was given; null when not known.</param>
    /// <param name="manifestSha256">The SHA-256 of the manifest the run was given; null when not known.</param>
    public void Provenance(JsonElement provenance, JsonElement report, string? templateSha256, string? manifestSha256)
    {
        if (Raw(provenance, "frames") != Raw(m_dataset, "frames"))
            Add(PROVENANCE_FRAMES, "the provenance's frames are not dataset.json's");

        if (Raw(provenance, "options") != Raw(report, "options"))
            Add(PROVENANCE_OPTIONS, "the provenance's options are not the report's");

        if (Number(provenance, "render_options", "resolutionX") != Number(report, "options", "resolutionX")
            || Number(provenance, "render_options", "resolutionY") != Number(report, "options", "resolutionY"))
            Add(PROVENANCE_OPTIONS, "the Render options' resolution is not the run's");

        Alarm(Strings(report, "alarms").ToHashSet(StringComparer.Ordinal), VisionRunWords.ALARM_BLENDER_VERSIONS, Strings(provenance, "blender", "versions").Count() > 1, "the provenance's Blender versions");

        if (templateSha256 != null && Text(provenance, "template_sha256") != templateSha256)
            Add(PROVENANCE_TEMPLATE, "the provenance's template is not the one the run was given (SHA-256)");

        if (manifestSha256 != null && Text(provenance, "manifest_sha256") != manifestSha256)
            Add(PROVENANCE_MANIFEST, "the provenance's manifest is not the one the run was given (SHA-256)");
    }

    #endregion

    #region Tools

    private void Name(string file, JsonElement document, string written)
    {
        var name = Text(document, "schema");
        if (name == written)
            return;

        Add(SCHEMA, VisionDocumentWords.PREVIOUS_SCHEMAS.Contains(name)
            ? $"{file} is {name}, which Vision 1.0.0 wrote: {written} is read"
            : $"{file} does not name {written} as its format");
    }

    private void Disputes(JsonElement summary, IReadOnlyList<JsonElement> disputes)
    {
        if (Number(summary, "disputes") != disputes.Count)
            Add(INTEGRITY_DISPUTES, $"integrity counts {Number(summary, "disputes")} dispute(s) and lists {disputes.Count}");

        var outcomes = disputes.GroupBy(dispute => Text(dispute, "outcome"), StringComparer.Ordinal).ToDictionary(group => group.Key, group => (long)group.Count(), StringComparer.Ordinal);
        foreach (var outcome in VisionRunWords.DISPUTE_OUTCOMES)
        {
            if (Number(summary, "dispute_outcomes", outcome) != outcomes.GetValueOrDefault(outcome))
                Add(INTEGRITY_DISPUTES, $"integrity counts {Number(summary, "dispute_outcomes", outcome)} dispute(s) {outcome}, its list {outcomes.GetValueOrDefault(outcome)}");
        }

        if (Number(summary, "disputes_resolved") != outcomes.GetValueOrDefault(VisionRunWords.RESOLVED))
            Add(INTEGRITY_DISPUTES, "integrity's disputes resolved are not its list's");

        foreach (var dispute in disputes.Where(dispute => At(dispute, "frames_beyond_tolerance").ValueKind == JsonValueKind.Array))
        {
            var differ = Numbers(dispute, "frames_that_differ").ToHashSet();
            if (Numbers(dispute, "frames_beyond_tolerance").Any(frame => !differ.Contains(frame)))
                Add(INTEGRITY_FRAMES_BEYOND, $"the dispute of chunk {Number(dispute, "chunk")} lists a frame beyond the tolerance whose digests do not differ");
        }

        var disputed = m_samples.Where(sample => sample.Status == VisionRunWords.DISPUTED).Select(sample => sample.Frame).ToHashSet();
        var standing = disputes.Where(dispute => Text(dispute, "outcome") != VisionRunWords.RESOLVED)
            .SelectMany(dispute => Enumerable.Range((int)Number(dispute, "first_frame"), (int)Math.Max(0, Number(dispute, "last_frame") - Number(dispute, "first_frame") + 1)))
            .ToHashSet();
        if (!disputed.SetEquals(standing))
            Add(INTEGRITY_DISPUTED, "the frames disputed in samples.jsonl are not the frames of the disputes that stand");
    }

    /// <summary>
    /// The recheck round, which every run lists: a reason when it sent chunks and none when it did not; a dispute in a
    /// run that ran it; and no chunk left on one copy without it in a run that caught a lie.
    /// </summary>
    private void Recheck(JsonElement summary, IReadOnlyList<JsonElement> fanOuts, int disputes)
    {
        var recheck = fanOuts.FirstOrDefault(fanOut => Text(fanOut, "round") == VisionRunWords.RECHECK);
        if (recheck.ValueKind != JsonValueKind.Object)
        {
            Add(INTEGRITY_RECHECK, "integrity lists no recheck round");
            return;
        }

        var sent = Number(recheck, "chunks") > 0;
        var reason = At(recheck, "reason").ValueKind == JsonValueKind.String;
        if (sent != reason)
            Add(INTEGRITY_RECHECK, sent ? "the recheck round sent chunks and says no reason" : "the recheck round says a reason and sent nothing");
        if (sent && disputes == 0)
            Add(INTEGRITY_RECHECK, "the recheck round ran in a run without a dispute");
        if (Number(summary, "lies") > 0 && Number(summary, "one_copy") > 0 && !sent)
            Add(INTEGRITY_RECHECK, "a run that caught a lie left chunks on one copy without the recheck round");
    }

    private void Counts(string rule, string what, JsonElement counts, IReadOnlyList<string> words, IEnumerable<string> items)
    {
        var counted = items.GroupBy(item => item, StringComparer.Ordinal).ToDictionary(group => group.Key, group => (long)group.Count(), StringComparer.Ordinal);
        foreach (var word in words)
        {
            if (Number(counts, word) != counted.GetValueOrDefault(word))
            {
                Add(rule, $"{what}: {word} {Number(counts, word)}, where samples.jsonl gives {counted.GetValueOrDefault(word)}");
                return;
            }
        }

        foreach (var word in counted.Keys.Where(word => !words.Contains(word)))
        {
            Add(rule, $"{what}: samples.jsonl has a word the list does not ({Shown(word)})");
            return;
        }
    }

    private void Alarm(HashSet<string> alarms, string alarm, bool due, string because)
    {
        if (alarms.Contains(alarm) != due)
            Add(REPORT_ALARMS, $"the alarm {alarm} is {(due ? "missing" : "raised")}: {because} {(due ? "calls for it" : "does not")}");
    }

    private void Add(string rule, string detail)
    {
        Found.Add(new VisionViolationData { Rule = rule, Detail = detail });
    }

    private static string Shown(string text)
    {
        return text.Length <= 40 ? text : text[..40] + "...";
    }

    #endregion

    #region Properties

    /// <summary>What does not hold, in the order the rules found it.</summary>
    public List<VisionViolationData> Found { get; } = [];

    #endregion
}
