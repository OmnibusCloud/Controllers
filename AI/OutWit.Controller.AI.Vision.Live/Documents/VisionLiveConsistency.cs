using System.Globalization;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Writing;
using static OutWit.Controller.AI.Vision.Live.Documents.VisionLiveJson;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// Holds the documents of a run to each other, as the controller writes them from one ledger: <c>samples.jsonl</c> is
/// one line a frame of the range, and the report, <c>dataset.json</c>, the integrity document and the provenance count
/// what it lists; the shards are positional and hold the frames that name them; the report's classes are the COCO
/// files' sums; the alarms follow from the counts; the provenance names the range, the options and the inputs. The
/// model package carries no validator of its own: these are the rules its writers keep, each with its word.
/// </summary>
internal sealed class VisionLiveConsistency
{
    #region Constants

    /// <summary>The largest archive of a shard: 256 MiB.</summary>
    public const long MAX_SHARD_BYTES = 256L * 1024 * 1024;

    private const double SHARE_TOLERANCE = 1e-4;

    #endregion

    #region Fields

    private readonly VisionLiveRunFolder m_run;

    private readonly List<VisionLiveViolation> m_violations;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the check.
    /// </summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="violations">Where what does not hold goes.</param>
    public VisionLiveConsistency(VisionLiveRunFolder run, List<VisionLiveViolation> violations)
    {
        m_run = run;
        m_violations = violations;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Holds the documents to each other.
    /// </summary>
    /// <param name="totals">The classes the COCO files hold, summed over the shards; null when not every COCO file was read.</param>
    /// <param name="cocoAnnotations">The annotations the COCO files hold; null when not every COCO file was read.</param>
    /// <param name="templateSha256">The SHA-256 of the template the run was given; null when not known.</param>
    /// <param name="manifestSha256">The SHA-256 of the manifest the run was given; null when not known.</param>
    public void Check(IReadOnlyDictionary<int, VisionLiveCategoryTotals>? totals, long? cocoAnnotations, string? templateSha256, string? manifestSha256)
    {
        if (m_run.Dataset is not { } dataset || m_run.Report is not { } report || m_run.Integrity is not { } integrity || m_run.Provenance is not { } provenance)
        {
            Add("documents", "a document is missing or no JSON: the documents are not held to each other");
            return;
        }

        if (m_run.SamplesUnreadable)
        {
            Add("samples_range", "a line of samples.jsonl is not one JSON value");
            return;
        }

        var samples = m_run.Samples;
        var ok = samples.Where(sample => sample.Status == VisionRunWords.OK).ToList();
        Samples(samples);
        Report(report, samples, ok);
        Dataset(dataset, report, samples, ok);
        Shards(report, ok);
        Integrity(report, integrity, samples);
        Provenance(provenance, report, templateSha256, manifestSha256);
        if (totals != null && cocoAnnotations != null)
            Categories(dataset, report, totals, cocoAnnotations.Value, ok.Count);
    }

    #endregion

    #region Tools

    private void Samples(IReadOnlyList<VisionLiveSample> samples)
    {
        var first = m_run.FirstFrame;
        var last = m_run.LastFrame;
        var frames = samples.Select(sample => sample.Frame).ToList();
        if (last < first || !frames.SequenceEqual(Enumerable.Range(first, Math.Max(0, last - first + 1))))
            Add("samples_range", $"samples.jsonl lists {frames.Count} frame(s), not every frame {first}..{last} once in order");

        foreach (var sample in samples)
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
                Add("samples_word", $"samples.jsonl frame {sample.Frame}: neither ok in a shard nor left out with its word");
                break;
            }
        }
    }

    private void Report(JsonElement report, IReadOnlyList<VisionLiveSample> samples, IReadOnlyList<VisionLiveSample> ok)
    {
        if (Number(report, "frames", "total") != samples.Count)
            Add("report_total", $"the report counts {Number(report, "frames", "total")} frame(s), samples.jsonl lists {samples.Count}");

        Counts("report_by_status", "the report's frames by status", At(report, "frames", "by_status"), VisionRunWords.STATUSES, samples.Select(sample => sample.Status));
        Counts("report_by_assurance", "the report's frames by assurance", At(report, "frames", "by_assurance"), VisionRunWords.ASSURANCES, ok.Select(sample => sample.Assurance));
        var empty = ok.Count(sample => sample.Objects == 0);
        if (Number(report, "frames", "without_objects") != empty)
            Add("report_without_objects", $"the report counts {Number(report, "frames", "without_objects")} frame(s) without objects, samples.jsonl {empty}");

        var structural = samples.Where(sample => sample.Status == VisionRunWords.STRUCTURAL).Select(sample => sample.Structural ?? "");
        Counts("report_structural", "the report's structural failures by word", At(report, "structural_by_word"), VisionRunWords.STRUCTURAL_WORDS, structural);

        var bytes = m_run.Shards.Select(shard => shard.ImagesBytes).Order().ToList();
        var stated = (Number(report, "shards", "count"), Nullable(report, "shards", "image_bytes", "min"), Nullable(report, "shards", "image_bytes", "median"), Nullable(report, "shards", "image_bytes", "max"));
        var given = ((long)bytes.Count, bytes.Count > 0 ? bytes[0] : (long?)null, bytes.Count > 0 ? (long?)VisionDocuments.NearestRank(bytes, 0.5) : null, bytes.Count > 0 ? bytes[^1] : (long?)null);
        if (stated != given)
            Add("report_shards", "the report's shards (count, image bytes min, median, max) are not dataset.json's");
    }

    private void Dataset(JsonElement dataset, JsonElement report, IReadOnlyList<VisionLiveSample> samples, IReadOnlyList<VisionLiveSample> ok)
    {
        if (Number(dataset, "images") != ok.Count || m_run.Shards.Sum(shard => shard.Images) != ok.Count)
            Add("dataset_images", $"dataset.json holds {Number(dataset, "images")} image(s) in shards of {m_run.Shards.Sum(shard => shard.Images)}, samples.jsonl {ok.Count} frame(s) ok");

        foreach (var word in new[] { VisionRunWords.STRUCTURAL, VisionRunWords.DISPUTED, VisionRunWords.NO_RESULT })
        {
            var counted = samples.Count(sample => sample.Status == word);
            if (Number(dataset, "excluded", word) != counted)
                Add("dataset_excluded", $"dataset.json leaves out {Number(dataset, "excluded", word)} frame(s) as {word}, samples.jsonl {counted}");
        }

        if (At(dataset, "assurance").GetRawTextOrEmpty() != At(report, "frames", "by_assurance").GetRawTextOrEmpty())
            Add("dataset_assurance", "dataset.json's assurance is not the report's");

        if (Text(dataset, "name") != Text(report, "name"))
            Add("dataset_name", "dataset.json and the report name different datasets");
    }

    private void Shards(JsonElement report, IReadOnlyList<VisionLiveSample> ok)
    {
        var byShard = ok.GroupBy(sample => sample.Shard ?? "", StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var previous = int.MinValue;
        foreach (var shard in m_run.Shards)
        {
            if (!IsShardName(shard.Name) || shard.ImagesFile != VisionDocumentWords.ImagesFile(shard.Name) || shard.AnnotationsFile != VisionDocumentWords.AnnotationsFile(shard.Name))
                Add("shard_names", $"{Shown(shard.Name)}: not a positional name, or its files are not named after it");

            if (shard.FirstFrame <= previous || shard.LastFrame < shard.FirstFrame)
                Add("shard_order", $"{Shown(shard.Name)}: the shards do not follow the frames' order");
            previous = shard.LastFrame;

            var held = byShard.GetValueOrDefault(shard.Name) ?? [];
            if (held.Count != shard.Images || held.Any(sample => sample.Frame < shard.FirstFrame || sample.Frame > shard.LastFrame))
                Add("shard_frames", $"{Shown(shard.Name)}: holds {shard.Images} image(s) of {shard.FirstFrame}..{shard.LastFrame}, samples.jsonl names it for {held.Count} frame(s) ok, not all in its range");

            if (shard.ImagesBytes > MAX_SHARD_BYTES)
                Add("shard_size", $"{Shown(shard.Name)}: its archive is {shard.ImagesBytes} bytes, over 256 MiB");

            var coco = m_run.FileOf(shard.AnnotationsFile);
            if (coco == null)
                Add("coco_file", $"{Shown(shard.Name)}: its COCO file {Shown(shard.AnnotationsFile)} is not in the folder");
            else if (VisionLiveRunFolder.Describe(coco).Sha256 != shard.AnnotationsSha256)
                Add("coco_sha256", $"{Shown(shard.Name)}: its COCO file is not the one dataset.json names by SHA-256");
        }

        foreach (var name in byShard.Keys.Where(name => m_run.Shards.All(shard => shard.Name != name)))
            Add("shard_frames", $"samples.jsonl names a shard dataset.json does not have ({Shown(name)})");

        if (Number(report, "shards", "count") != m_run.Shards.Count)
            Add("report_shards", $"the report counts {Number(report, "shards", "count")} shard(s), dataset.json {m_run.Shards.Count}");
    }

    private void Integrity(JsonElement report, JsonElement integrity, IReadOnlyList<VisionLiveSample> samples)
    {
        var summary = At(integrity, "summary");
        var alarms = Strings(report, "alarms").ToHashSet(StringComparer.Ordinal);
        var rate = Double(report, "options", "samplingRate");
        Alarm(alarms, VisionRunWords.ALARM_LIES, Number(summary, "lies") > 0, "integrity's lies");
        Alarm(alarms, VisionRunWords.ALARM_DISPUTED, samples.Any(sample => sample.Status == VisionRunWords.DISPUTED), "a frame disputed in samples.jsonl");
        Alarm(alarms, VisionRunWords.ALARM_NOT_BOUND, rate > 0 && Text(summary, "binding") != VisionRunWords.BOUND, "the binding of a run that asked for copies");
        Alarm(alarms, VisionRunWords.ALARM_SAMPLING_SHORT, rate > 0 && Text(summary, "sampling") != VisionRunWords.AS_ASKED, "the sampling of a run that asked for copies");
        var structural = samples.Count(sample => sample.Status == VisionRunWords.STRUCTURAL);
        Alarm(alarms, VisionRunWords.ALARM_STRUCTURAL, samples.Count > 0 && structural > samples.Count * VisionRunWords.STRUCTURAL_ALARM_SHARE, "the structural failures");

        if (Text(summary, "sampling") != Text(report, "sampling", "state") || Double(summary, "sampling_rate") != Double(report, "sampling", "rate"))
            Add("integrity_sampling", "integrity's sampling is not the report's");

        var disputes = At(integrity, "disputes").ValueKind == JsonValueKind.Array ? At(integrity, "disputes").EnumerateArray().ToList() : [];
        if (Number(summary, "disputes") != disputes.Count)
            Add("integrity_disputes", $"integrity counts {Number(summary, "disputes")} dispute(s) and lists {disputes.Count}");

        var outcomes = disputes.GroupBy(dispute => Text(dispute, "outcome"), StringComparer.Ordinal).ToDictionary(group => group.Key, group => (long)group.Count(), StringComparer.Ordinal);
        foreach (var outcome in VisionRunWords.DISPUTE_OUTCOMES)
        {
            if (Number(summary, "dispute_outcomes", outcome) != outcomes.GetValueOrDefault(outcome))
                Add("integrity_disputes", $"integrity counts {Number(summary, "dispute_outcomes", outcome)} dispute(s) {outcome}, its list {outcomes.GetValueOrDefault(outcome)}");
        }

        if (Number(summary, "disputes_resolved") != outcomes.GetValueOrDefault(VisionRunWords.RESOLVED))
            Add("integrity_disputes", "integrity's disputes resolved are not its list's");

        foreach (var dispute in disputes.Where(dispute => At(dispute, "frames_beyond_tolerance").ValueKind == JsonValueKind.Array))
        {
            var differ = At(dispute, "frames_that_differ").ValueKind == JsonValueKind.Array
                ? At(dispute, "frames_that_differ").EnumerateArray().Select(frame => frame.GetInt64()).ToHashSet()
                : [];
            if (At(dispute, "frames_beyond_tolerance").EnumerateArray().Any(frame => !differ.Contains(frame.GetInt64())))
                Add("integrity_frames_beyond", $"the dispute of chunk {Number(dispute, "chunk")} lists a frame beyond the tolerance whose digests do not differ");
        }

        var fanOuts = At(integrity, "fan_outs").ValueKind == JsonValueKind.Array ? At(integrity, "fan_outs").EnumerateArray().ToList() : [];
        var recheck = fanOuts.FirstOrDefault(fanOut => Text(fanOut, "round") == VisionRunWords.RECHECK);
        if (recheck.ValueKind == JsonValueKind.Object)
        {
            var sent = Number(recheck, "chunks") > 0;
            var reason = At(recheck, "reason").ValueKind == JsonValueKind.String;
            if (sent != reason)
                Add("integrity_recheck", sent ? "the recheck round sent chunks and says no reason" : "the recheck round says a reason and sent nothing");
            if (sent && disputes.Count == 0)
                Add("integrity_recheck", "the recheck round ran in a run without a dispute");
            if (Number(summary, "lies") > 0 && Number(summary, "one_copy") > 0 && !sent)
                Add("integrity_recheck", "a run that caught a lie left chunks on one copy without the recheck round");
        }

        var disputedFrames = samples.Where(sample => sample.Status == VisionRunWords.DISPUTED).Select(sample => sample.Frame).ToHashSet();
        var standing = disputes.Where(dispute => Text(dispute, "outcome") != VisionRunWords.RESOLVED)
            .SelectMany(dispute => Enumerable.Range((int)Number(dispute, "first_frame"), (int)(Number(dispute, "last_frame") - Number(dispute, "first_frame") + 1))).ToHashSet();
        if (!disputedFrames.SetEquals(standing))
            Add("integrity_disputed", "the frames disputed in samples.jsonl are not the frames of the disputes that stand");

        if (Number(summary, "no_result") != 0 && samples.All(sample => sample.Status != VisionRunWords.NO_RESULT))
            Add("integrity_no_result", "integrity counts chunks without a result, samples.jsonl no frame");

        if (Number(summary, "results_bound") + Number(summary, "results_unbound") == 0 && Text(summary, "binding") != VisionRunWords.NONE)
            Add("integrity_binding", "a binding is named for a run whose results are counted neither bound nor unbound");
    }

    private void Provenance(JsonElement provenance, JsonElement report, string? templateSha256, string? manifestSha256)
    {
        if (At(provenance, "frames").GetRawTextOrEmpty() != At(m_run.Dataset!.Value, "frames").GetRawTextOrEmpty())
            Add("provenance_frames", "the provenance's frames are not dataset.json's");

        if (At(provenance, "options").GetRawTextOrEmpty() != At(report, "options").GetRawTextOrEmpty())
            Add("provenance_options", "the provenance's options are not the report's");

        if (Number(provenance, "render_options", "resolutionX") != Number(report, "options", "resolutionX")
            || Number(provenance, "render_options", "resolutionY") != Number(report, "options", "resolutionY"))
            Add("provenance_options", "the Render options' resolution is not the run's");

        if (templateSha256 != null && Text(provenance, "template_sha256") != templateSha256)
            Add("provenance_template", "the provenance's template is not the one the run was given (SHA-256)");

        if (manifestSha256 != null && Text(provenance, "manifest_sha256") != manifestSha256)
            Add("provenance_manifest", "the provenance's manifest is not the one the run was given (SHA-256)");
    }

    private void Categories(JsonElement dataset, JsonElement report, IReadOnlyDictionary<int, VisionLiveCategoryTotals> totals, long annotations, int ok)
    {
        if (Number(dataset, "annotations") != annotations)
            Add("dataset_annotations", $"dataset.json counts {Number(dataset, "annotations")} annotation(s), the COCO files hold {annotations}");

        var categories = At(report, "categories").ValueKind == JsonValueKind.Array ? At(report, "categories").EnumerateArray().ToList() : [];
        if (Number(dataset, "categories") != categories.Count)
            Add("dataset_categories", "dataset.json's count of classes is not the report's");

        foreach (var category in categories)
        {
            var id = (int)Number(category, "id");
            if (!totals.TryGetValue(id, out var total))
            {
                Add("report_categories", $"the report's class {id} is not in the COCO files");
                continue;
            }

            var areas = total.Areas.Order().ToList();
            var given = (areas.Count, total.Frames, areas.Sum(), total.Dominant, ok - total.Frames);
            var stated = (Number(category, "instances"), Number(category, "frames"), Number(category, "pixels"), Number(category, "frames_dominant"), Number(category, "frames_without"));
            if (stated != ((long)given.Item1, given.Item2, given.Item3, given.Item4, (long)given.Item5))
                Add("report_categories", $"the report's class {Shown(total.Name)}: instances, frames, pixels, dominant or frames without are not the COCO files' sums");

            var median = areas.Count > 0 ? VisionDocuments.NearestRank(areas, 0.5) : (long?)null;
            var p5 = areas.Count > 0 ? VisionDocuments.NearestRank(areas, 0.05) : (long?)null;
            var p95 = areas.Count > 0 ? VisionDocuments.NearestRank(areas, 0.95) : (long?)null;
            if ((Nullable(category, "area", "median"), Nullable(category, "area", "p5"), Nullable(category, "area", "p95")) != (median, p5, p95))
                Add("report_categories", $"the report's class {Shown(total.Name)}: the areas' median, p5 or p95 is not the COCO files'");

            var share = ok > 0 ? (double)(ok - total.Frames) / ok : 0;
            if (Math.Abs(Double(category, "share_without") - share) > SHARE_TOLERANCE)
                Add("report_categories", $"the report's class {Shown(total.Name)}: its share without is not {share.ToString("0.####", CultureInfo.InvariantCulture)}");
        }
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
            Add("report_alarms", $"the alarm {alarm} is {(due ? "missing" : "raised")}: {because} {(due ? "calls for it" : "does not")}");
    }

    private void Add(string rule, string detail)
    {
        m_violations.Add(new VisionLiveViolation(rule, detail));
    }

    private static bool IsShardName(string name)
    {
        return name.Length == 11 && name.StartsWith("shard-", StringComparison.Ordinal) && name[6..].All(char.IsAsciiDigit);
    }

    private static long? Nullable(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : null;
    }

    private static double Double(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        return value.ValueKind == JsonValueKind.Number ? value.GetDouble() : double.NaN;
    }

    private static string Shown(string text)
    {
        return text.Length <= 40 ? text : text[..40] + "...";
    }

    #endregion
}
