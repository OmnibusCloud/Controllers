using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// The rules a <c>render-annotations/1</c> row is held to beyond its shape, before a host
/// compares it: an <c>ok</c> row names its frame's entry and the SHA-256 of its bytes, its index is
/// integral, its values are exactly its background and its objects, at most 4,096 of them, and every
/// object's mask is COCO's compressed RLE as pycocotools writes it, with the object's own pixel count
/// and box; the masks do not overlap, and with the background they cover the frame. A row that is not
/// <c>ok</c> has no image and no objects, and an index its status reads. Every row's label digest is
/// the one its labels give. No image is decoded: a mask's pixels and box come from its runs.
/// </summary>
public static class VisionRowCheck
{
    #region Functions

    /// <summary>
    /// The first rule a row breaks.
    /// </summary>
    /// <param name="row">The row, of the format's shape.</param>
    /// <returns>One of <see cref="VisionAnnotationsWords.ROW"/>; null when the row holds.</returns>
    public static string? Check(VisionAnnotationRow row)
    {
        var word = row.Status == RenderAnnotationStatus.OK ? CheckOk(row) : CheckOther(row);
        if (word != null)
            return word;

        return string.Equals(row.LabelDigest, VisionLabelDigest.OfFrame(row), StringComparison.Ordinal)
            ? null
            : VisionAnnotationsWords.DIGEST;
    }

    /// <summary>
    /// The runs of every object of an <c>ok</c> row, by its <c>pass_index</c>.
    /// </summary>
    /// <param name="row">A row <see cref="Check"/> took.</param>
    /// <returns>The runs, column-major, in the row's object order.</returns>
    /// <exception cref="InvalidDataException">An object's RLE is not one of the frame's.</exception>
    public static IReadOnlyList<(int PassIndex, uint[] Runs)> RunsOf(VisionAnnotationRow row)
    {
        var runs = new List<(int, uint[])>(row.Objects.Count);
        foreach (var item in row.Objects)
        {
            if (!VisionRle.TryDecode(item.Rle, row.Width, row.Height, out var decoded))
                throw new InvalidDataException($"the RLE of object {item.PassIndex} of frame {row.Frame} is not one of the frame's");
            runs.Add((item.PassIndex, decoded));
        }

        return runs;
    }

    #endregion

    #region Tools

    private static string? CheckOk(VisionAnnotationRow row)
    {
        if (row.Objects.Count > VisionAnnotationsReader.MAX_OBJECTS)
            return VisionAnnotationsWords.OBJECTS;

        var expected = new List<int>(row.Objects.Count + 1);
        if (row.BackgroundPixels > 0)
            expected.Add(0);
        expected.AddRange(row.Objects.Select(item => item.PassIndex));
        if (!row.Integral || !row.Values.SequenceEqual(expected))
            return VisionAnnotationsWords.OBJECTS;

        if (!string.Equals(row.Image, VisionImageArchiveChecker.EntryName(row.Frame), StringComparison.Ordinal) || !VisionLabelDigest.IsSha256(row.ImageSha256))
            return VisionAnnotationsWords.IMAGE;

        var area = (long)row.Width * row.Height;
        var intervals = new List<(long Start, long End)>();
        long covered = 0;
        foreach (var item in row.Objects)
        {
            if (!VisionRle.TryDecode(item.Rle, row.Width, row.Height, out var runs))
                return VisionAnnotationsWords.RLE;

            var pixels = VisionRle.PixelsOf(runs);
            if (pixels <= 0 || pixels != item.Pixels)
                return VisionAnnotationsWords.PIXELS;

            if (!VisionRle.BoxOf(runs, row.Height).SequenceEqual(item.Box))
                return VisionAnnotationsWords.BOX;

            long position = 0;
            for (var i = 0; i < runs.Length; i++)
            {
                if (i % 2 == 1)
                    intervals.Add((position, position + runs[i]));
                position += runs[i];
            }

            covered += pixels;
        }

        intervals.Sort((left, right) => left.Start.CompareTo(right.Start));
        for (var i = 1; i < intervals.Count; i++)
        {
            if (intervals[i].Start < intervals[i - 1].End)
                return VisionAnnotationsWords.COVERAGE;
        }

        return covered + row.BackgroundPixels == area ? null : VisionAnnotationsWords.COVERAGE;
    }

    private static string? CheckOther(VisionAnnotationRow row)
    {
        if (row.Image != null || row.ImageSha256 != null || row.Objects.Count > 0)
            return VisionAnnotationsWords.STATUS_FIELDS;

        var holds = row.Status switch
        {
            RenderAnnotationStatus.SIZE_MISMATCH => !row.Integral && row.Values.Count == 0 && row.BackgroundPixels == 0 && row.Layer == null,
            RenderAnnotationStatus.INDEX_NOT_INTEGRAL => !row.Integral && row.Values.Count == 0,
            RenderAnnotationStatus.INDEX_OUT_OF_RANGE => row.Integral && row.Values.Count == 0,
            _ => row.Integral
        };

        return holds ? null : VisionAnnotationsWords.STATUS_FIELDS;
    }

    #endregion
}
