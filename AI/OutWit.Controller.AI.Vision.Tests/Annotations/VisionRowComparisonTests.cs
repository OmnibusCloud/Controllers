using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Annotations;

/// <summary>
/// The tolerance comparison reproduces Render's <c>annotations.compare_rows</c>, the tolerance rule, on
/// the vectors Python wrote: the three platforms' renders of one frame (equal digests), the real pairs (Render's
/// rows of two frames from Linux, Windows and macOS, macOS one pixel apart on a boundary), the changes
/// within the rule (one pixel; as many as the limit allows, at 64² and on a frame whose boundary raises
/// the limit), and pairs crafted to break each clause alone (a pixel past the limit, a pixel off the
/// boundary of one copy, a count off by three, a box off by two, an object missing or added), a status
/// or a size that differs. Every measure is Python's. A chunk agrees when every frame does.
/// </summary>
[TestFixture]
public sealed class VisionRowComparisonTests
{
    #region Vector Tests

    [Test]
    public void EveryPairComparesAsPythonComparesItTest()
    {
        var pairs = VisionToleranceVectors.Read();

        Assert.Multiple(() =>
        {
            foreach (var pair in pairs)
            {
                var a = Read(pair.A);
                var b = Read(pair.B);
                var result = VisionRowComparison.Compare(a, b);
                var python = pair.Python;

                Assert.That(result.Agree, Is.EqualTo(python.GetProperty("agree").GetString()), pair.Name);
                Assert.That(result.Measured, Is.EqualTo(python.TryGetProperty("pixels_differ", out _)), $"{pair.Name}: measured");
                if (!result.Measured)
                    continue;

                Assert.That(result.ObjectsDiffer, Is.EqualTo(python.GetProperty("objects_differ").GetInt32()), $"{pair.Name}: objects_differ");
                Assert.That(result.PixelsDiffer, Is.EqualTo(python.GetProperty("pixels_differ").GetInt64()), $"{pair.Name}: pixels_differ");
                Assert.That(result.Limit, Is.EqualTo(python.GetProperty("limit").GetInt64()), $"{pair.Name}: limit");
                Assert.That(result.BoundaryPixels, Is.EqualTo(python.GetProperty("boundary_pixels").GetInt64()), $"{pair.Name}: boundary_pixels");
                Assert.That(result.OffBoundaryInOne, Is.EqualTo(python.GetProperty("off_boundary_in_one").GetInt64()), $"{pair.Name}: off_boundary_in_one");
                Assert.That(result.OffBoundaryInBoth, Is.EqualTo(python.GetProperty("off_boundary_in_both").GetInt64()), $"{pair.Name}: off_boundary_in_both");
                Assert.That(result.CountDelta, Is.EqualTo(python.GetProperty("count_delta").GetInt64()), $"{pair.Name}: count_delta");
                Assert.That(result.BoxDelta, Is.EqualTo(python.GetProperty("box_delta").GetInt64()), $"{pair.Name}: box_delta");
            }
        });
    }

    [Test]
    public void TheVectorsHoldEveryOutcomeAndBreakEveryClauseTest()
    {
        var names = VisionToleranceVectors.Read().ToDictionary(pair => pair.Name, pair => pair.Python.GetProperty("agree").GetString());

        Assert.Multiple(() =>
        {
            Assert.That(names.Where(pair => pair.Key.StartsWith("platforms-", StringComparison.Ordinal)).Select(pair => pair.Value),
                Is.EqualTo(new[] { VisionRowComparison.DIGEST, VisionRowComparison.DIGEST, VisionRowComparison.DIGEST }), "Linux, Windows and macOS rendered frame 1 to one digest");
            foreach (var frame in new[] { 5, 33 })
            {
                Assert.That(names[$"real-frame-{frame}-linux-windows"], Is.EqualTo(VisionRowComparison.DIGEST), $"frame {frame}: Linux and Windows");
                Assert.That(names[$"real-frame-{frame}-linux-macos"], Is.EqualTo(VisionRowComparison.TOLERANCE), $"frame {frame}: Linux and macOS");
                Assert.That(names[$"real-frame-{frame}-windows-macos"], Is.EqualTo(VisionRowComparison.TOLERANCE), $"frame {frame}: Windows and macOS");
            }
            foreach (var name in new[] { "tolerance-one-pixel", "tolerance-at-the-limit", "stripes-at-the-limit" })
                Assert.That(names[name], Is.EqualTo(VisionRowComparison.TOLERANCE), name);
            foreach (var name in new[]
                     {
                         "clause-pixels-past-the-limit", "clause-boundary-in-one-copy", "clause-boundary-in-neither-copy", "clause-count", "clause-box",
                         "clause-objects-missing", "clause-objects-added", "status-differs", "size-differs", "stripes-past-the-limit"
                     })
                Assert.That(names[name], Is.EqualTo(VisionRowComparison.DIFFER), name);
        });
    }

    [TestCase("real-frame-5-linux-macos", 3524)]
    [TestCase("real-frame-5-windows-macos", 3524)]
    [TestCase("real-frame-33-linux-macos", 3997)]
    [TestCase("real-frame-33-windows-macos", 3997)]
    public void TheRealPairIsOnePixelApartOnABoundaryTest(string name, long boundaryPixels)
    {
        var pair = VisionToleranceVectors.Read().Single(item => item.Name == name);

        var result = VisionRowComparison.Compare(Read(pair.A), Read(pair.B));

        Assert.Multiple(() =>
        {
            Assert.That(result.Agree, Is.EqualTo(VisionRowComparison.TOLERANCE));
            Assert.That((result.ObjectsDiffer, result.PixelsDiffer, result.Limit), Is.EqualTo((0, 1L, 4L)), "the same objects, one pixel, within the limit of 4");
            Assert.That(result.BoundaryPixels, Is.EqualTo(boundaryPixels));
            Assert.That((result.OffBoundaryInOne, result.OffBoundaryInBoth), Is.EqualTo((0L, 0L)), "on a boundary in both copies");
            Assert.That((result.CountDelta, result.BoxDelta), Is.EqualTo((1L, 0L)), "a pixel count off by one, every box the same");
        });
    }

    #endregion

    #region Chunk Tests

    [Test]
    public void AChunkAgreesByDigestWithinTheToleranceOrNotAtAllTest()
    {
        var pairs = VisionToleranceVectors.Read().ToDictionary(pair => pair.Name);
        var platform = Read(pairs["platforms-linux-windows"].A);
        var oneOff = Read(pairs["tolerance-one-pixel"].B);
        var broken = Read(pairs["clause-count"].B);
        var other = VisionTestRows.Ok(2, 4, 3, [1, 0, 0, 0, 1, 0, 0, 7, 1, 0, 0, 7]);

        Assert.Multiple(() =>
        {
            Assert.That(VisionRowComparison.CompareChunks([platform, other], [platform, other]), Is.EqualTo(VisionRowComparison.DIGEST));
            Assert.That(VisionRowComparison.CompareChunks([platform, other], [oneOff, other]), Is.EqualTo(VisionRowComparison.TOLERANCE));
            Assert.That(VisionRowComparison.CompareChunks([platform, other], [broken, other]), Is.EqualTo(VisionRowComparison.DIFFER));
            Assert.That(VisionRowComparison.CompareChunks([platform, other], [platform]), Is.EqualTo(VisionRowComparison.DIFFER), "another set of frames");
            Assert.That(VisionRowComparison.FramesThatDiffer([platform, other], [oneOff, other]), Is.EqualTo(new[] { 1 }));
        });
    }

    [Test]
    public void TheLabelImageIsTheRowsMasksColumnMajorTest()
    {
        // 4 wide, 3 high, row-major.
        int[] labels = [1, 0, 0, 0, 1, 0, 0, 7, 1, 0, 0, 7];
        var row = VisionTestRows.Ok(1, 4, 3, labels);

        // Column-major: down each column.
        Assert.That(VisionRowComparison.Labels(row), Is.EqualTo(new[] { 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 7, 7 }));
    }

    #endregion

    #region Tools

    private static VisionAnnotationRow Read(string line)
    {
        var reading = VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(line));
        Assert.That(reading.Word, Is.Null);
        return reading.Row!;
    }

    #endregion
}
