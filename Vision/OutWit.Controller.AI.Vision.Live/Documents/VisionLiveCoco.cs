using System.Text.Json;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Writing;
using static OutWit.Controller.AI.Vision.Live.Documents.VisionLiveJson;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// Holds the COCO files of a run's shards, one at a time, to the format the controller writes and to the run's other
/// documents, with the model's own RLE decoder (no pycocotools needed): the images of a shard are exactly its frames
/// <c>ok</c> in <c>samples.jsonl</c>, each named by its archive entry, of the run's resolution; every annotation's id is
/// frame x 65,536 + pass_index, its mask decodes for the frame, its area is its mask's pixels and its box its mask's box,
/// it is no crowd; an image has as many annotations as its line of <c>samples.jsonl</c> has objects; the classes are the
/// same in every file and, given the manifest, the manifest's, each instance of the class its pass_index maps to. It sums
/// every class over the shards for the report to be held to.
/// </summary>
internal sealed class VisionLiveCoco
{
    #region Constants

    /// <summary>The most violations kept of one rule in one file.</summary>
    public const int MAX_PER_FILE = 5;

    private const long ID_FACTOR = 65536;

    #endregion

    #region Fields

    private readonly VisionLiveRunFolder m_run;

    private readonly VisionManifestData? m_manifest;

    private readonly List<VisionLiveViolation> m_violations;

    private string? m_categories;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the check.
    /// </summary>
    /// <param name="run">The run's folder.</param>
    /// <param name="manifest">The manifest the run was given; null when it is not known.</param>
    /// <param name="violations">Where what does not hold goes.</param>
    public VisionLiveCoco(VisionLiveRunFolder run, VisionManifestData? manifest, List<VisionLiveViolation> violations)
    {
        m_run = run;
        m_manifest = manifest;
        m_violations = violations;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Holds every shard's COCO file that is in the folder.
    /// </summary>
    /// <returns>The files read and the annotations in them.</returns>
    public (int Files, long Annotations) CheckAll()
    {
        var okByShard = m_run.Samples.Where(sample => sample.Status == VisionRunWords.OK && sample.Shard != null)
            .GroupBy(sample => sample.Shard!, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.ToDictionary(sample => sample.Frame), StringComparer.Ordinal);
        var files = 0;
        long annotations = 0;
        foreach (var shard in m_run.Shards)
        {
            var path = m_run.FileOf(shard.AnnotationsFile);
            if (path == null)
                continue;

            files++;
            annotations += Check(shard, path, okByShard.GetValueOrDefault(shard.Name) ?? []);
        }

        return (files, annotations);
    }

    #endregion

    #region Tools

    private long Check(VisionLiveShard shard, string path, IReadOnlyDictionary<int, VisionLiveSample> ok)
    {
        var file = shard.AnnotationsFile;
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(path));
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            Add("coco_json", $"{file}: not one JSON value");
            return 0;
        }

        var categories = At(root, "categories");
        var categoriesText = categories.ValueKind == JsonValueKind.Array ? categories.GetRawText() : "";
        if (m_categories == null)
        {
            m_categories = categoriesText;
            Learn(categories);
        }
        else if (!string.Equals(m_categories, categoriesText, StringComparison.Ordinal))
        {
            Add("coco_categories", $"{file}: its categories are not the first file's");
        }

        var width = m_run.Width;
        var height = m_run.Height;
        var images = At(root, "images").ValueKind == JsonValueKind.Array ? At(root, "images").EnumerateArray().ToList() : [];
        var ids = images.Select(image => (int)Number(image, "id")).ToList();
        if (!ids.SequenceEqual(ok.Keys.Order()))
            Add("coco_images", $"{file}: images [{Short(ids)}], where samples.jsonl has the frames [{Short(ok.Keys.Order())}] ok in {shard.Name}");

        var bad = 0;
        foreach (var image in images)
        {
            var frame = (int)Number(image, "id");
            if (Text(image, "file_name") != VisionImageArchiveChecker.EntryName(frame) || Number(image, "width") != width || Number(image, "height") != height)
            {
                if (bad++ < MAX_PER_FILE)
                    Add("coco_image", $"{file} image {frame}: not named by its archive entry, or not {width}x{height}");
            }
        }

        var counted = new Dictionary<int, int>();
        var perImage = new Dictionary<(int Frame, int Category), long>();
        long annotations = 0;
        bad = 0;
        foreach (var annotation in At(root, "annotations").ValueKind == JsonValueKind.Array ? At(root, "annotations").EnumerateArray() : Enumerable.Empty<JsonElement>())
        {
            annotations++;
            var frame = (int)Number(annotation, "image_id");
            var passIndex = (int)Number(annotation, "pass_index");
            var category = (int)Number(annotation, "category_id");
            counted[frame] = counted.GetValueOrDefault(frame) + 1;
            var problem = Annotation(annotation, frame, passIndex, category, width, height, out var pixels);
            if (problem != null)
            {
                if (bad++ < MAX_PER_FILE)
                    Add(problem.Value.Rule, $"{file} annotation {Text(annotation, "id")} (frame {frame}): {problem.Value.Detail}");
                continue;
            }

            if (Totals.TryGetValue(category, out var totals))
                totals.Areas.Add(pixels);
            perImage[(frame, category)] = perImage.GetValueOrDefault((frame, category)) + pixels;
        }

        foreach (var (frame, sample) in ok)
        {
            if (counted.GetValueOrDefault(frame) != (sample.Objects ?? 0))
            {
                Add("coco_objects", $"{file} frame {frame}: {counted.GetValueOrDefault(frame)} annotation(s), samples.jsonl says {sample.Objects} object(s)");
                break;
            }
        }

        var frameArea = (long)width * height;
        foreach (var ((_, category), pixels) in perImage)
        {
            if (!Totals.TryGetValue(category, out var totals))
                continue;

            totals.Frames++;
            if (frameArea > 0 && pixels > frameArea * VisionDocuments.DOMINANT_SHARE)
                totals.Dominant++;
        }

        return annotations;
    }

    private (string Rule, string Detail)? Annotation(JsonElement annotation, int frame, int passIndex, int category, int width, int height, out long pixels)
    {
        pixels = 0;
        if (Number(annotation, "id") != frame * ID_FACTOR + passIndex)
            return ("coco_id", "its id is not frame x 65,536 + pass_index");

        if (!Totals.ContainsKey(category))
            return ("coco_category", "its class is not one of the file's");

        if (m_manifest != null && m_manifest.Instances.FirstOrDefault(instance => instance.PassIndex == passIndex)?.CategoryId != category)
            return ("coco_category", "its class is not the one the manifest maps its pass_index to");

        if (Number(annotation, "iscrowd") != 0)
            return ("coco_crowd", "a crowd");

        var size = Longs(At(annotation, "segmentation", "size"));
        if (size is not [var rows, var columns] || rows != height || columns != width)
            return ("coco_mask", $"its mask is not of the frame's size [{height}, {width}]");

        if (!VisionRle.TryDecode(Text(annotation, "segmentation", "counts"), width, height, out var runs))
            return ("coco_mask", "its mask is not an RLE pycocotools writes for the frame");

        pixels = VisionRle.PixelsOf(runs);
        if (pixels == 0 || Number(annotation, "area") != pixels)
            return ("coco_area", $"its area is not its mask's {pixels} pixels");

        var box = VisionRle.BoxOf(runs, height);
        if (Longs(At(annotation, "bbox")) is not { Count: 4 } bbox || !bbox.SequenceEqual(box.Select(value => (long)value)))
            return ("coco_box", "its box is not its mask's box");

        return null;
    }

    /// <summary>The whole numbers of an array; null when it is no array of whole numbers.</summary>
    private static List<long>? Longs(JsonElement array)
    {
        if (array.ValueKind != JsonValueKind.Array)
            return null;

        var values = new List<long>();
        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt64(out var value))
                return null;

            values.Add(value);
        }

        return values;
    }

    private void Learn(JsonElement categories)
    {
        if (categories.ValueKind != JsonValueKind.Array)
            return;

        foreach (var category in categories.EnumerateArray())
            Totals.TryAdd((int)Number(category, "id"), new VisionLiveCategoryTotals((int)Number(category, "id"), Text(category, "name")));

        if (m_manifest == null)
            return;

        var listed = categories.EnumerateArray().Select(category => (Number(category, "id"), Text(category, "name"), Text(category, "supercategory"))).ToList();
        var manifest = m_manifest.Categories.Select(category => ((long)category.Id, category.Name, category.Supercategory)).ToList();
        if (!listed.SequenceEqual(manifest))
            Add("coco_categories", "the COCO files' categories are not the manifest's");
    }

    private void Add(string rule, string detail)
    {
        m_violations.Add(new VisionLiveViolation(rule, detail));
    }

    private static string Short(IEnumerable<int> values)
    {
        var list = values.ToList();
        return list.Count <= 6 ? string.Join(",", list) : $"{string.Join(",", list.Take(3))},...,{list[^1]} ({list.Count})";
    }

    #endregion

    #region Properties

    /// <summary>Every class of the COCO files, summed over the shards read.</summary>
    public Dictionary<int, VisionLiveCategoryTotals> Totals { get; } = [];

    #endregion
}
