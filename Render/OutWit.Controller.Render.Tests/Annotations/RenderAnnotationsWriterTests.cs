using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// The rows of <c>render-annotations/1</c> and the label digests: a row's keys in their order with no
/// whitespace, a line feed after each; a frame's digest over the canonical text of its labels (never its
/// image, its layer or its status); a package's digest over the frames' digests, one a line; and the row and
/// blob limits.
/// </summary>
[TestFixture]
public sealed class RenderAnnotationsWriterTests
{
    #region Row Tests

    [Test]
    public void ARowIsWrittenWithItsKeysInOrderTest()
    {
        var line = Encoding.UTF8.GetString(RenderAnnotationsWriter.Serialize(Row()));
        var digest = RenderLabelDigest.OfFrame(Row());

        Assert.That(line, Is.EqualTo(
            "{\"schema\":\"render-annotations/1\",\"frame\":17,\"width\":4,\"height\":3,\"status\":\"ok\",\"layer\":\"ViewLayer\"," +
            "\"image\":\"images/frame_000000017.png\",\"image_sha256\":\"" + new string('a', 64) + "\"," +
            "\"index\":{\"integral\":true,\"values\":[0,1,7],\"background_pixels\":7}," +
            "\"objects\":[{\"pass_index\":1,\"pixels\":3,\"box\":[0,0,1,3],\"rle\":\"039\"},{\"pass_index\":7,\"pixels\":2,\"box\":[3,1,1,2],\"rle\":\":2\"}]," +
            "\"label_digest\":\"" + digest + "\"}\n"));
    }

    [Test]
    public void ARowWithoutLabelsHasNullsAndNoObjectsTest()
    {
        var row = new RenderAnnotationRow { Frame = 5, Width = 64, Height = 32, Status = RenderAnnotationStatus.SIZE_MISMATCH };
        using var document = JsonDocument.Parse(RenderAnnotationsWriter.Serialize(row));
        var root = document.RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(root.EnumerateObject().Select(property => property.Name), Is.EqualTo(new[]
            {
                "schema", "frame", "width", "height", "status", "layer", "image", "image_sha256", "index", "objects", "label_digest"
            }));
            Assert.That(root.GetProperty("layer").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(root.GetProperty("image").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(root.GetProperty("image_sha256").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(root.GetProperty("index").GetProperty("integral").GetBoolean(), Is.False);
            Assert.That(root.GetProperty("objects").GetArrayLength(), Is.Zero);
        });
    }

    #endregion

    #region Digest Tests

    [Test]
    public void TheCanonicalTextHoldsTheLabelsOnlyTest()
    {
        Assert.That(RenderLabelDigest.CanonicalText(Row()), Is.EqualTo(
            "{\"frame\":17,\"width\":4,\"height\":3,\"index\":{\"integral\":true,\"values\":[0,1,7],\"background_pixels\":7}," +
            "\"objects\":[{\"pass_index\":1,\"pixels\":3,\"box\":[0,0,1,3],\"rle\":\"039\"},{\"pass_index\":7,\"pixels\":2,\"box\":[3,1,1,2],\"rle\":\":2\"}]}"));
    }

    [Test]
    public void ABackslashOfTheRleIsWrittenAsTwoTest()
    {
        // A 1x50 frame whose object is its last six pixels: pycocotools writes the runs [44, 6] as "\\16".
        var mask = new byte[50];
        mask.AsSpan(44).Fill(1);
        var item = RenderRle.EncodeMask(mask, 1, 50);
        var row = new RenderAnnotationRow { Frame = 1, Width = 1, Height = 50, Integral = true, Values = [0, 1], BackgroundPixels = 44, Objects = [item] };

        Assert.Multiple(() =>
        {
            Assert.That(item.Counts, Is.EqualTo("\\16"));
            Assert.That(RenderLabelDigest.CanonicalText(row), Does.EndWith("\"rle\":\"\\\\16\"}]}"));
            Assert.That(Encoding.UTF8.GetString(RenderAnnotationsWriter.Serialize(row)), Does.Contain("\"rle\":\"\\\\16\"}"));
        });
    }

    [Test]
    public void TheFrameDigestIsTheShaOfTheCanonicalTextTest()
    {
        var expected = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(RenderLabelDigest.CanonicalText(Row()))));

        Assert.Multiple(() =>
        {
            Assert.That(RenderLabelDigest.OfFrame(Row()), Is.EqualTo(expected));
            Assert.That(RenderLabelDigest.OfFrame(Row()), Is.EqualTo("ebc5f94243a4444f636aa37d754c9dcade7aa6006e85cac6c3048f48ed561f90"),
                "the digest annotations.py (Python, json.dumps) gives the same row: the README's example");
            Assert.That(RenderLabelDigest.OfPackage([RenderLabelDigest.OfFrame(Row())]), Is.EqualTo("f98868da644e41b40cc2c61987ca247382078210302ee5c1ab282d2a9b71d7fc"));
        });
    }

    [Test]
    public void NeitherTheImageNorTheLayerNorTheStatusMovesTheDigestTest()
    {
        var other = new RenderAnnotationRow
        {
            Frame = 17, Width = 4, Height = 3, Status = RenderAnnotationStatus.OK, Layer = "Another", Image = "x", ImageSha256 = new string('b', 64),
            Integral = true, Values = [0, 1, 7], BackgroundPixels = 7, Objects = Row().Objects
        };

        Assert.Multiple(() =>
        {
            Assert.That(RenderLabelDigest.OfFrame(other), Is.EqualTo(RenderLabelDigest.OfFrame(Row())));
            Assert.That(RenderLabelDigest.OfFrame(new RenderAnnotationRow { Frame = 18, Width = 4, Height = 3, Integral = true, Values = [0, 1, 7], BackgroundPixels = 7, Objects = Row().Objects }),
                Is.Not.EqualTo(RenderLabelDigest.OfFrame(Row())), "the frame number is in it");
        });
    }

    [Test]
    public void ThePackageDigestIsTheShaOfTheFrameDigestsOneALineTest()
    {
        using var output = new MemoryStream();
        var writer = new RenderAnnotationsWriter(output);
        writer.Write(Row());
        var second = new RenderAnnotationRow { Frame = 18, Width = 4, Height = 3, Status = RenderAnnotationStatus.INDEX_NOT_INTEGRAL, Layer = "ViewLayer", BackgroundPixels = 12 };
        writer.Write(second);

        var text = RenderLabelDigest.OfFrame(Row()) + "\n" + RenderLabelDigest.OfFrame(second) + "\n";
        var expected = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

        Assert.Multiple(() =>
        {
            Assert.That(writer.Rows, Is.EqualTo(2));
            Assert.That(writer.PackageDigest, Is.EqualTo(expected));
            Assert.That(writer.Length, Is.EqualTo(output.Length));
            Assert.That(Encoding.UTF8.GetString(output.ToArray()).Split('\n'), Has.Length.EqualTo(3), "two lines, each ended");
        });
    }

    #endregion

    #region Limit Tests

    [Test]
    public void MoreThan4096ObjectsIsLabelsTooLargeTest()
    {
        var objects = Enumerable.Range(1, 4097).Select(value => new RenderRleObject { Value = value, Pixels = 1, Box = [0, 0, 1, 1], Counts = "01" }).ToList();
        var row = new RenderAnnotationRow { Frame = 1, Width = 100, Height = 100, Status = RenderAnnotationStatus.OK, Integral = true, Values = [0], Objects = objects, Image = "i", ImageSha256 = "s" };

        var (written, line) = RenderAnnotationsWriter.Limit(row);

        Assert.Multiple(() =>
        {
            Assert.That(written.Status, Is.EqualTo(RenderAnnotationStatus.LABELS_TOO_LARGE));
            Assert.That(written.Objects, Is.Empty);
            Assert.That(written.Image, Is.Null);
            Assert.That(line.Length, Is.LessThan(1024));
        });
    }

    [Test]
    public void ARowOverOneMebibyteIsLabelsTooLargeTest()
    {
        var huge = new RenderRleObject { Value = 1, Pixels = 1, Box = [0, 0, 1, 1], Counts = new string('0', RenderAnnotationsWriter.MAX_ROW_BYTES) };
        var row = new RenderAnnotationRow { Frame = 1, Width = 100, Height = 100, Status = RenderAnnotationStatus.OK, Integral = true, Values = [0, 1], Objects = [huge] };

        var (written, _) = RenderAnnotationsWriter.Limit(row);

        Assert.That(written.Status, Is.EqualTo(RenderAnnotationStatus.LABELS_TOO_LARGE));
    }

    [Test]
    public void ABlobOverItsLimitIsAFaultTest()
    {
        using var output = new MemoryStream();
        var writer = new RenderAnnotationsWriter(output, maxBytes: 1000);
        writer.Write(Row());

        var exception = Assert.Throws<RenderAnnotatedFaultException>(() =>
        {
            for (var frame = 18; frame < 40; frame++)
                writer.Write(new RenderAnnotationRow { Frame = frame, Width = 4, Height = 3, Status = RenderAnnotationStatus.SIZE_MISMATCH });
        });

        Assert.Multiple(() =>
        {
            Assert.That(exception!.Fault, Is.EqualTo(RenderAnnotatedFault.ANNOTATIONS_TOO_LARGE));
            Assert.That(RenderAnnotationsWriter.MAX_BLOB_BYTES, Is.EqualTo(64L * 1024 * 1024));
            Assert.That(output.Length, Is.LessThanOrEqualTo(1000), "nothing past the limit is written");
        });
    }

    #endregion

    #region Tools

    /// <summary>
    /// A 4x3 frame: object 1 in the first column, object 7 in the last column's two lower rows. pycocotools
    /// writes object 1 (runs 0, 3, 9) as "039" and object 7 (runs 10, 2) as ":2".
    /// </summary>
    private static RenderAnnotationRow Row()
    {
        float[] index =
        [
            1, 0, 0, 0,
            1, 0, 0, 7,
            1, 0, 0, 7
        ];
        var objects = RenderRle.Encode(index, 4, 3);
        return new RenderAnnotationRow
        {
            Frame = 17,
            Width = 4,
            Height = 3,
            Status = RenderAnnotationStatus.OK,
            Layer = "ViewLayer",
            Image = RenderImageArchive.EntryName(17),
            ImageSha256 = new string('a', 64),
            Integral = true,
            Values = [0, 1, 7],
            BackgroundPixels = 7,
            Objects = objects
        };
    }

    #endregion
}
