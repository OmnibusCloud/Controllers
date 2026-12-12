using System.Globalization;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Writing;
using static OutWit.Controller.AI.Vision.Live.Documents.VisionLiveJson;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// Holds the documents of a run to each other: the model's validator (<see cref="VisionDocumentsValidator"/>, the rules
/// the controller's writers keep, each with its word) on the five documents, and what needs the run's folder: each
/// shard's COCO file there and the one <c>dataset.json</c> names, and the report's classes the COCO files' sums.
/// </summary>
internal sealed class VisionLiveConsistency
{
    #region Constants

    /// <summary>The largest archive of a shard: 256 MiB.</summary>
    public const long MAX_SHARD_BYTES = VisionDocumentsValidator.MAX_SHARD_BYTES;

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

        foreach (var violation in VisionDocumentsValidator.Check(dataset, m_run.SampleRows, report, integrity, provenance, templateSha256, manifestSha256))
            Add(violation.Rule, violation.Detail);

        CocoFiles();
        if (totals != null && cocoAnnotations != null)
            Categories(dataset, report, totals, cocoAnnotations.Value, m_run.Samples.Count(sample => sample.Status == VisionRunWords.OK));
    }

    #endregion

    #region Tools

    private void CocoFiles()
    {
        foreach (var shard in m_run.Shards)
        {
            var coco = m_run.FileOf(shard.AnnotationsFile);
            if (coco == null)
                Add("coco_file", $"{Shown(shard.Name)}: its COCO file {Shown(shard.AnnotationsFile)} is not in the folder");
            else if (VisionLiveRunFolder.Describe(coco).Sha256 != shard.AnnotationsSha256)
                Add("coco_sha256", $"{Shown(shard.Name)}: its COCO file is not the one dataset.json names by SHA-256");
        }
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

    private void Add(string rule, string detail)
    {
        m_violations.Add(new VisionLiveViolation(rule, detail));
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
