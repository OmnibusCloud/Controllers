using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// Two copies of a frame, or of a chunk, compared by the tolerance rule. Copies agree bit for bit when
/// their label digests are equal. Cycles' object index can differ between the platforms' Blender builds
/// by a pixel or two on object boundaries, so two copies whose digests differ still agree when the
/// frame passes the tolerance rule: both rows <c>ok</c> and of one size; the same objects; at most
/// max(4, boundary pixels / 1000) differing pixels, each on an object boundary in <b>both</b> copies
/// (a pixel is on a boundary when a 4-neighbour inside the frame has another label); every pixel count
/// within ±2 and every box coordinate within ±1. The masks are decoded from the rows' RLE; no image is
/// read. This is the rule of Render's <c>annotations.compare_rows</c>, and the tests hold it to that
/// function's results on Render's vectors and on pairs crafted to break each clause.
/// </summary>
public static class VisionRowComparison
{
    #region Constants

    /// <summary>The label digests are equal: the same labels, bit for bit.</summary>
    public const string DIGEST = "digest";

    /// <summary>The digests differ and the tolerance rule holds.</summary>
    public const string TOLERANCE = "tolerance";

    /// <summary>Neither: the copies disagree.</summary>
    public const string DIFFER = "differ";

    /// <summary>Every result, in the order the rule tries them.</summary>
    public static readonly IReadOnlyList<string> RESULTS = [DIGEST, TOLERANCE, DIFFER];

    /// <summary>The fewest differing pixels the rule allows a frame.</summary>
    public const int MIN_PIXELS = 4;

    /// <summary>The rule allows one differing pixel in this many boundary pixels.</summary>
    public const int BOUNDARY_PIXELS_PER_PIXEL = 1000;

    /// <summary>The largest difference of an object's pixel count.</summary>
    public const int MAX_COUNT_DELTA = 2;

    /// <summary>The largest difference of a box coordinate.</summary>
    public const int MAX_BOX_DELTA = 1;

    #endregion

    #region Functions

    /// <summary>
    /// Two copies of one frame.
    /// </summary>
    /// <param name="a">One copy's row, taken by <see cref="VisionAnnotationsReader"/>.</param>
    /// <param name="b">The other's.</param>
    /// <returns>How they compare, with the measures when the masks were compared.</returns>
    public static VisionComparison Compare(VisionAnnotationRow a, VisionAnnotationRow b)
    {
        if (string.Equals(a.LabelDigest, b.LabelDigest, StringComparison.Ordinal))
            return new VisionComparison(DIGEST, false, 0, 0, 0, 0, 0, 0, 0, 0);

        if (a.Status != b.Status || a.Status != RenderAnnotationStatus.OK || a.Width != b.Width || a.Height != b.Height)
            return new VisionComparison(DIFFER, false, 0, 0, 0, 0, 0, 0, 0, 0);

        var width = a.Width;
        var height = a.Height;
        var labelsA = Labels(a);
        var labelsB = Labels(b);
        var boundaryA = Boundary(labelsA, width, height);
        var boundaryB = Boundary(labelsB, width, height);

        long pixelsDiffer = 0, offInOne = 0, offInBoth = 0, countA = 0, countB = 0;
        for (var p = 0; p < labelsA.Length; p++)
        {
            if (boundaryA[p])
                countA++;
            if (boundaryB[p])
                countB++;
            if (labelsA[p] == labelsB[p])
                continue;

            pixelsDiffer++;
            if (!(boundaryA[p] && boundaryB[p]))
                offInOne++;
            if (!boundaryA[p] && !boundaryB[p])
                offInBoth++;
        }

        var boundaryPixels = Math.Min(countA, countB);
        var limit = Math.Max(MIN_PIXELS, boundaryPixels / BOUNDARY_PIXELS_PER_PIXEL);

        var objectsA = a.Objects.ToDictionary(item => item.PassIndex);
        var objectsB = b.Objects.ToDictionary(item => item.PassIndex);
        var objectsDiffer = objectsA.Keys.Count(key => !objectsB.ContainsKey(key)) + objectsB.Keys.Count(key => !objectsA.ContainsKey(key));
        long countDelta = 0, boxDelta = 0;
        foreach (var (passIndex, itemA) in objectsA)
        {
            if (!objectsB.TryGetValue(passIndex, out var itemB))
                continue;

            countDelta = Math.Max(countDelta, Math.Abs(itemA.Pixels - itemB.Pixels));
            for (var i = 0; i < 4; i++)
                boxDelta = Math.Max(boxDelta, Math.Abs((long)itemA.Box[i] - itemB.Box[i]));
        }

        var agree = objectsDiffer == 0 && pixelsDiffer <= limit && offInOne == 0 && countDelta <= MAX_COUNT_DELTA && boxDelta <= MAX_BOX_DELTA
            ? TOLERANCE
            : DIFFER;
        return new VisionComparison(agree, true, objectsDiffer, pixelsDiffer, limit, boundaryPixels, offInOne, offInBoth, countDelta, boxDelta);
    }

    /// <summary>
    /// Two copies of one chunk: <see cref="DIGEST"/> when every frame's digest is equal (their package
    /// digests are then equal too), <see cref="TOLERANCE"/> when they hold the same frames and each frame
    /// agrees by digest or by the tolerance rule, <see cref="DIFFER"/> otherwise.
    /// </summary>
    /// <param name="a">One copy's rows, in frame order.</param>
    /// <param name="b">The other's.</param>
    /// <returns>How they compare.</returns>
    public static string CompareChunks(IReadOnlyList<VisionAnnotationRow> a, IReadOnlyList<VisionAnnotationRow> b)
    {
        if (a.Count != b.Count || !a.Select(row => row.Frame).SequenceEqual(b.Select(row => row.Frame)))
            return DIFFER;

        var result = DIGEST;
        for (var i = 0; i < a.Count; i++)
        {
            var frame = Compare(a[i], b[i]).Agree;
            if (frame == DIFFER)
                return DIFFER;
            if (frame == TOLERANCE)
                result = TOLERANCE;
        }

        return result;
    }

    /// <summary>
    /// The frames of two copies of a chunk whose label digests differ, for the author's diagnosis.
    /// </summary>
    /// <param name="a">One copy's rows.</param>
    /// <param name="b">The other's.</param>
    /// <returns>The frames, ascending, that are in both and whose digests differ.</returns>
    public static IReadOnlyList<int> FramesThatDiffer(IReadOnlyList<VisionAnnotationRow> a, IReadOnlyList<VisionAnnotationRow> b)
    {
        var digests = b.ToDictionary(row => row.Frame, row => row.LabelDigest);
        return [.. a.Where(row => digests.TryGetValue(row.Frame, out var digest) && digest != row.LabelDigest).Select(row => row.Frame).Order()];
    }

    /// <summary>
    /// The frames of two answers of a chunk whose rows disagree beyond the tolerance rule (<see cref="Compare"/> is
    /// <c>differ</c>), ascending: of <see cref="FramesThatDiffer"/>, those an honest platform's difference does not
    /// explain. A frame that only one of them has is not listed.
    /// </summary>
    /// <param name="a">One answer's rows.</param>
    /// <param name="b">The other's.</param>
    /// <returns>The frames.</returns>
    public static IReadOnlyList<int> FramesBeyondTolerance(IReadOnlyList<VisionAnnotationRow> a, IReadOnlyList<VisionAnnotationRow> b)
    {
        var rows = b.ToDictionary(row => row.Frame);
        return [.. a.Where(row => rows.TryGetValue(row.Frame, out var other) && Compare(row, other).Agree == DIFFER).Select(row => row.Frame).Order()];
    }

    /// <summary>
    /// The object index a row's masks give, column-major: the <c>pass_index</c> of each pixel, 0 for the
    /// background.
    /// </summary>
    /// <param name="row">An <c>ok</c> row <see cref="VisionAnnotationsReader"/> took.</param>
    /// <returns>Width × height labels, down each column, columns left to right.</returns>
    /// <exception cref="InvalidDataException">An object's RLE is not one of the frame's, or two masks overlap.</exception>
    public static int[] Labels(VisionAnnotationRow row)
    {
        var labels = new int[checked(row.Width * row.Height)];
        foreach (var (passIndex, runs) in VisionRowCheck.RunsOf(row))
        {
            if (!VisionRle.Paint(runs, passIndex, labels))
                throw new InvalidDataException($"objects of frame {row.Frame} overlap");
        }

        return labels;
    }

    #endregion

    #region Tools

    /// <summary>
    /// Where a pixel has a 4-neighbour inside the frame with another label.
    /// </summary>
    private static bool[] Boundary(int[] labels, int width, int height)
    {
        var boundary = new bool[labels.Length];
        for (var x = 0; x < width; x++)
        {
            for (var y = 0; y < height; y++)
            {
                var p = x * height + y;
                var value = labels[p];
                boundary[p] = (y > 0 && labels[p - 1] != value)
                              || (y < height - 1 && labels[p + 1] != value)
                              || (x > 0 && labels[p - height] != value)
                              || (x < width - 1 && labels[p + height] != value);
            }
        }

        return boundary;
    }

    #endregion
}
