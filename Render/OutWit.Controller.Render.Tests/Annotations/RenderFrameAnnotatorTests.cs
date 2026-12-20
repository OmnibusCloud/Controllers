using System.Security.Cryptography;
using System.Text.Json;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Mock;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// A frame's row from its two files: every EXR fixture gives exactly its golden row (the labels OpenEXR,
/// numpy and pycocotools give, with the same label digest); every structural word comes where its check
/// fails, in the order the checks run.
/// </summary>
[TestFixture]
public sealed class RenderFrameAnnotatorTests
{
    #region Golden Tests

    [Test]
    public void EveryFixtureGivesItsGoldenRowTest()
    {
        var checkedCases = 0;
        foreach (var golden in RenderAnnotationFixtures.Golden())
        {
            var file = golden.GetProperty("file").GetString()!;
            if (!golden.TryGetProperty("row", out var expected))
                continue;

            var width = golden.GetProperty("width").GetInt32();
            var height = golden.GetProperty("height").GetInt32();
            var png = RenderTestPng.Build(width, height, before: RenderTestPng.BLENDER_CHUNKS);
            var (row, image) = RenderFrameAnnotator.Annotate(1, width, height, RenderAnnotationFixtures.Read(file), png);

            AssertRow(file, row, golden, expected);
            Assert.That(image != null, Is.EqualTo(row.Status == RenderAnnotationStatus.OK), $"{file}: an image for an ok row only");
            checkedCases++;
        }

        Assert.That(checkedCases, Is.EqualTo(10), "every fixture with a golden row");
    }

    [Test]
    public void TheRigGivesOneDigestOnEveryPlatformTest()
    {
        var digests = new[] { "rig-64-linux.exr", "rig-64-windows.exr", "rig-64-macos.exr" }
            .Select(file => RenderLabelDigest.OfFrame(Annotate(file).Row))
            .Distinct()
            .ToList();

        Assert.That(digests, Has.Count.EqualTo(1), "at 64x64 the three platforms' frames have the same labels");
    }

    #endregion

    #region Status Tests

    [Test]
    public void AnOkRowNamesItsFilteredImageTest()
    {
        var (row, image) = Annotate("crafted-objects.exr");

        Assert.Multiple(() =>
        {
            Assert.That(row.Status, Is.EqualTo(RenderAnnotationStatus.OK));
            Assert.That(row.Image, Is.EqualTo("images/frame_000000001.png"));
            Assert.That(row.ImageSha256, Is.EqualTo(Convert.ToHexStringLower(SHA256.HashData(image!))));
            Assert.That(RenderTestPng.ChunkTypes(image!), Is.EqualTo(new[] { "IHDR", "sRGB", "gAMA", "cHRM", "pHYs", "IDAT", "IEND" }));
        });
    }

    [Test]
    public void APngOfAnotherSizeIsSizeMismatchAndTheIndexIsNotReadTest()
    {
        var (row, image) = RenderFrameAnnotator.Annotate(1, 64, 64, RenderAnnotationFixtures.Read("crafted-objects.exr"), RenderTestPng.Build(64, 63));

        Assert.Multiple(() =>
        {
            Assert.That(row.Status, Is.EqualTo(RenderAnnotationStatus.SIZE_MISMATCH));
            Assert.That(row.Integral, Is.False);
            Assert.That(row.Values, Is.Empty);
            Assert.That(row.Layer, Is.Null);
            Assert.That(image, Is.Null);
        });
    }

    [Test]
    public void AnExrOfAnotherSizeIsSizeMismatchTest()
    {
        var (row, _) = RenderFrameAnnotator.Annotate(1, 32, 64, RenderAnnotationFixtures.Read("crafted-objects.exr"), RenderTestPng.Build(32, 64));

        Assert.That(row.Status, Is.EqualTo(RenderAnnotationStatus.SIZE_MISMATCH));
    }

    [Test]
    public void AnInvalidImageKeepsTheIndexButNoObjectsTest()
    {
        var (row, image) = RenderFrameAnnotator.Annotate(1, 64, 64, RenderAnnotationFixtures.Read("crafted-objects.exr"), RenderTestPng.Build(64, 64, colorType: 6));

        Assert.Multiple(() =>
        {
            Assert.That(row.Status, Is.EqualTo(RenderAnnotationStatus.IMAGE_INVALID));
            Assert.That(row.Integral, Is.True);
            Assert.That(row.Values, Is.EqualTo(new[] { 0, 1, 2, 3, 7, 12, 32767 }));
            Assert.That(row.Objects, Is.Empty);
            Assert.That(row.Image, Is.Null);
            Assert.That(image, Is.Null);
        });
    }

    [Test]
    public void TheIndexChecksComeBeforeTheImageCheckTest()
    {
        var (row, _) = RenderFrameAnnotator.Annotate(1, 64, 64, RenderAnnotationFixtures.Read("crafted-not-integral.exr"), RenderTestPng.Build(64, 64, depth: 16));

        Assert.That(row.Status, Is.EqualTo(RenderAnnotationStatus.INDEX_NOT_INTEGRAL));
    }

    [Test]
    public void APngCutShortIsAFaultNotARowTest()
    {
        var png = RenderTestPng.Build(64, 64);

        var exception = Assert.Throws<RenderAnnotatedFaultException>(() =>
            RenderFrameAnnotator.Annotate(1, 64, 64, RenderAnnotationFixtures.Read("crafted-objects.exr"), png[..(png.Length / 2)]));

        Assert.That(exception!.Fault, Is.EqualTo(RenderAnnotatedFault.BLENDER_FAILED), "another render of the frame is good: the chunk is sent again, the frame is not lost");
    }

    [Test]
    public void ARefusedExrIsAFaultNotARowTest()
    {
        var exr = RenderAnnotationFixtures.Read("rig-64-linux.exr");
        var truncated = exr[..(exr.Length / 2)];

        var exception = Assert.Throws<RenderAnnotatedFaultException>(() => RenderFrameAnnotator.Annotate(1, 64, 64, truncated, RenderTestPng.Build(64, 64)));

        Assert.That(exception!.Fault, Is.EqualTo(RenderAnnotatedFault.EXR_UNREADABLE));
    }

    #endregion

    #region Tools

    private static (RenderAnnotationRow Row, byte[]? Image) Annotate(string file)
    {
        var golden = RenderAnnotationFixtures.Golden(file);
        var width = golden.GetProperty("width").GetInt32();
        var height = golden.GetProperty("height").GetInt32();
        return RenderFrameAnnotator.Annotate(1, width, height, RenderAnnotationFixtures.Read(file), RenderTestPng.Build(width, height, before: RenderTestPng.BLENDER_CHUNKS));
    }

    private static void AssertRow(string file, RenderAnnotationRow row, JsonElement golden, JsonElement expected)
    {
        var index = expected.GetProperty("index");
        var objects = expected.GetProperty("objects").EnumerateArray().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(row.Status, Is.EqualTo(golden.GetProperty("expect").GetString()), file);
            Assert.That(row.Layer, Is.EqualTo(golden.GetProperty("layer").GetString()), file);
            Assert.That(row.Integral, Is.EqualTo(index.GetProperty("integral").GetBoolean()), file);
            Assert.That(row.Values, Is.EqualTo(index.GetProperty("values").EnumerateArray().Select(value => value.GetInt32())), file);
            Assert.That(row.BackgroundPixels, Is.EqualTo(index.GetProperty("background_pixels").GetInt64()), file);
            Assert.That(row.Objects.Select(item => item.Value), Is.EqualTo(objects.Select(item => item.GetProperty("pass_index").GetInt32())), file);
            Assert.That(row.Objects.Select(item => item.Pixels), Is.EqualTo(objects.Select(item => item.GetProperty("pixels").GetInt64())), file);
            Assert.That(row.Objects.Select(item => string.Join(',', item.Box)),
                Is.EqualTo(objects.Select(item => string.Join(',', item.GetProperty("box").EnumerateArray().Select(value => value.GetInt32())))), file);
            Assert.That(row.Objects.Select(item => item.Counts), Is.EqualTo(objects.Select(item => item.GetProperty("rle").GetString())), file);
            Assert.That(RenderLabelDigest.OfFrame(row), Is.EqualTo(expected.GetProperty("label_digest").GetString()), $"{file}: the digest pycocotools' rows give");
        });
    }

    #endregion
}
