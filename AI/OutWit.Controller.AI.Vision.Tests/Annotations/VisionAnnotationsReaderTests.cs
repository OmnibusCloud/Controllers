using System.Text;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Tests.Mock;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Tests.Annotations;

/// <summary>
/// The reader of <c>render-annotations/1</c> takes every row Render writes (each status, an empty
/// frame, Render's README example) and refuses a row that breaks the format with the word of the first
/// rule it breaks: its size, its JSON, its keys and their order, its schema, its numbers, its status,
/// its index, its objects, its image, a status's fields, an RLE pycocotools could not have written, a
/// pixel count or a box that is not its mask's, masks that overlap or do not cover the frame with the
/// background, a digest that is not its labels'. A blob is taken whole or refused with the line it
/// broke on; a chunk's blob is held to its frames and to the package digest its result claims.
/// </summary>
[TestFixture]
public sealed class VisionAnnotationsReaderTests
{
    #region Constants

    // 4 wide, 3 high: object 1 in the first column, object 7 in the last column's two lower rows.
    private static readonly int[] LABELS = [1, 0, 0, 0, 1, 0, 0, 7, 1, 0, 0, 7];

    #endregion

    #region Row Tests

    [Test]
    public void RendersReadmeRowIsTakenTest()
    {
        const string line = "{\"schema\":\"render-annotations/1\",\"frame\":17,\"width\":4,\"height\":3,\"status\":\"ok\",\"layer\":\"ViewLayer\"," +
                            "\"image\":\"images/frame_000000017.png\",\"image_sha256\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\"," +
                            "\"index\":{\"integral\":true,\"values\":[0,1,7],\"background_pixels\":7}," +
                            "\"objects\":[{\"pass_index\":1,\"pixels\":3,\"box\":[0,0,1,3],\"rle\":\"039\"},{\"pass_index\":7,\"pixels\":2,\"box\":[3,1,1,2],\"rle\":\":2\"}]," +
                            "\"label_digest\":\"ebc5f94243a4444f636aa37d754c9dcade7aa6006e85cac6c3048f48ed561f90\"}";

        var reading = VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(line));

        Assert.Multiple(() =>
        {
            Assert.That(reading.Word, Is.Null);
            Assert.That(reading.Row!.Objects.Select(item => item.PassIndex), Is.EqualTo(new[] { 1, 7 }));
            Assert.That(reading.Row.Objects[1].Box, Is.EqualTo(new[] { 3, 1, 1, 2 }));
        });
    }

    [Test]
    public void EveryStatusRenderWritesIsTakenTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Word(VisionTestRows.Ok(1, 4, 3, LABELS)), Is.Null, "ok");
            Assert.That(Word(VisionTestRows.Ok(1, 4, 3, new int[12])), Is.Null, "a frame with no object");
            Assert.That(Word(VisionTestRows.Ok(1, 2, 1, [5, 5])), Is.Null, "a frame without background");
            foreach (var status in RenderAnnotationStatus.All.Skip(1))
                Assert.That(Word(VisionTestRows.Failed(1, 4, 3, status, LABELS)), Is.Null, status);
        });
    }

    [Test]
    public void EachRuleARowBreaksHasItsWordTest()
    {
        var ok = VisionTestRows.Line(VisionTestRows.Ok(17, 4, 3, LABELS));
        var digest = VisionTestRows.Ok(17, 4, 3, LABELS).LabelDigest;

        Assert.Multiple(() =>
        {
            Assert.That(Read("{\"schema\":"), Is.EqualTo(VisionAnnotationsWords.NOT_JSON));
            Assert.That(Read("[1,2]"), Is.EqualTo(VisionAnnotationsWords.NOT_JSON));
            Assert.That(Read(ok.Replace("\"frame\":17,\"width\":4,", "\"width\":4,\"frame\":17,", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.KEYS), "keys out of order");
            Assert.That(Read(ok.Replace("{\"schema\"", "{\"extra\":1,\"schema\"", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.KEYS), "a key more");
            Assert.That(Read(ok.Replace("\"schema\":\"render-annotations/1\",", "\"schema\":\"render-annotations/1\",\"schema\":\"render-annotations/1\",", StringComparison.Ordinal)),
                Is.EqualTo(VisionAnnotationsWords.KEYS), "a key twice");
            Assert.That(Read(ok.Replace("render-annotations/1", "render-annotations/2", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.SCHEMA));
            Assert.That(Read(ok.Replace("\"frame\":17", "\"frame\":17.0", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.NUMBER));
            Assert.That(Read(ok.Replace("\"width\":4", "\"width\":0", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.NUMBER));
            Assert.That(Read(ok.Replace("\"status\":\"ok\"", "\"status\":\"fine\"", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.STATUS));
            Assert.That(Read(ok.Replace("\"values\":[0,1,7]", "\"values\":[0,7,1]", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.INDEX));
            Assert.That(Read(ok.Replace("\"background_pixels\":7", "\"background_pixels\":13", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.INDEX), "more background than the frame");
            Assert.That(Read(ok.Replace("\"integral\":true", "\"integral\":1", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.INDEX));
            Assert.That(Read(ok.Replace("\"values\":[0,1,7]", "\"values\":[0,1]", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.OBJECTS), "values that are not the objects");
            Assert.That(Read(ok.Replace("\"box\":[0,0,1,3]", "\"box\":[0,0,1]", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.OBJECTS));
            Assert.That(Read(ok.Replace("frame_000000017", "frame_000000018", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.IMAGE));
            Assert.That(Read(ok.Replace("\"layer\":\"ViewLayer\"", "\"layer\":7", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.IMAGE));
            Assert.That(Read(ok.Replace("\"rle\":\"039\"", "\"rle\":\"03:\"", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.RLE));
            Assert.That(Read(ok.Replace("\"pixels\":3", "\"pixels\":4", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.PIXELS));
            Assert.That(Read(ok.Replace("\"box\":[0,0,1,3]", "\"box\":[0,0,1,2]", StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.BOX));
            Assert.That(Read(ok.Replace(digest, new string('0', 64), StringComparison.Ordinal)), Is.EqualTo(VisionAnnotationsWords.DIGEST));
        });
    }

    [Test]
    public void MasksThatOverlapOrLeaveAHoleAreRefusedTest()
    {
        var row = VisionTestRows.Ok(5, 4, 3, LABELS);
        var overlap = VisionTestRows.WithDigest(new VisionAnnotationRow
        {
            Frame = 5, Width = 4, Height = 3, Status = "ok", Layer = "ViewLayer", Image = row.Image, ImageSha256 = row.ImageSha256, Integral = true,
            Values = [0, 1, 2, 7], BackgroundPixels = 4,
            Objects = [row.Objects[0], new VisionAnnotationObject { PassIndex = 2, Pixels = 3, Box = [0, 0, 1, 3], Rle = "039" }, row.Objects[1]]
        });
        var hole = VisionTestRows.WithDigest(new VisionAnnotationRow
        {
            Frame = 5, Width = 4, Height = 3, Status = "ok", Layer = "ViewLayer", Image = row.Image, ImageSha256 = row.ImageSha256, Integral = true,
            Values = [0, 1, 7], BackgroundPixels = 6, Objects = row.Objects
        });

        Assert.Multiple(() =>
        {
            Assert.That(Word(overlap), Is.EqualTo(VisionAnnotationsWords.COVERAGE));
            Assert.That(Word(hole), Is.EqualTo(VisionAnnotationsWords.COVERAGE));
        });
    }

    [Test]
    public void ARowThatIsNotOkCarriesNoLabelsOfItsOwnTest()
    {
        var ok = VisionTestRows.Ok(5, 4, 3, LABELS);
        var withObjects = VisionTestRows.WithDigest(new VisionAnnotationRow
        {
            Frame = 5, Width = 4, Height = 3, Status = RenderAnnotationStatus.IMAGE_INVALID, Layer = "ViewLayer", Integral = true, Values = ok.Values,
            BackgroundPixels = ok.BackgroundPixels, Objects = ok.Objects
        });
        var readSize = VisionTestRows.WithDigest(new VisionAnnotationRow
        {
            Frame = 5, Width = 4, Height = 3, Status = RenderAnnotationStatus.SIZE_MISMATCH, Layer = "ViewLayer"
        });

        Assert.Multiple(() =>
        {
            Assert.That(Word(withObjects), Is.EqualTo(VisionAnnotationsWords.STATUS_FIELDS));
            Assert.That(Word(readSize), Is.EqualTo(VisionAnnotationsWords.STATUS_FIELDS), "a size_mismatch row whose index was read");
        });
    }

    [Test]
    public void ARowOverOneMebibyteIsRefusedBeforeItIsReadTest()
    {
        var line = new byte[VisionAnnotationsReader.MAX_ROW_BYTES];

        Assert.That(VisionAnnotationsReader.ReadLine(line).Word, Is.EqualTo(VisionAnnotationsWords.ROW_TOO_LARGE));
    }

    #endregion

    #region Blob Tests

    [Test]
    public void ABlobIsTakenWholeOrRefusedAtItsLineTest()
    {
        var rows = new[] { VisionTestRows.Ok(1, 4, 3, LABELS), VisionTestRows.Failed(2, 4, 3, RenderAnnotationStatus.INDEX_NOT_INTEGRAL, LABELS) };
        var blob = VisionTestRows.Blob(rows);
        var broken = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(blob).Replace("\"frame\":2", "\"frame\":\"2\"", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            var taken = VisionAnnotationsReader.ReadBlob(blob);
            Assert.That(taken.Taken, Is.True);
            Assert.That(taken.Rows.Select(row => row.Frame), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(VisionAnnotationsReader.ReadBlob([]).Rows, Is.Empty, "an empty blob is no row");

            var refused = VisionAnnotationsReader.ReadBlob(broken);
            Assert.That((refused.Word, refused.Line), Is.EqualTo((VisionAnnotationsWords.NUMBER, 2)));
            Assert.That(VisionAnnotationsReader.ReadBlob(blob[..^1]).Word, Is.EqualTo(VisionAnnotationsWords.LINE_FEED));
        });
    }

    [Test]
    public void AChunksBlobIsHeldToItsFramesAndItsClaimedDigestTest()
    {
        var rows = new[] { VisionTestRows.Ok(1, 4, 3, LABELS), VisionTestRows.Ok(2, 4, 3, new int[12]) };
        var blob = VisionTestRows.Blob(rows);
        var digest = VisionLabelDigest.OfPackage(rows.Select(row => row.LabelDigest));

        Assert.Multiple(() =>
        {
            Assert.That(VisionAnnotationsReader.ReadChunk(blob, [1, 2], digest).Taken, Is.True);
            Assert.That(VisionAnnotationsReader.ReadChunk(blob, [1, 2, 3], digest).Word, Is.EqualTo(VisionAnnotationsWords.FRAMES), "a frame missing");
            Assert.That(VisionAnnotationsReader.ReadChunk(VisionTestRows.Blob(rows.Reverse()), [1, 2], digest).Word, Is.EqualTo(VisionAnnotationsWords.FRAMES), "out of order");
            Assert.That(VisionAnnotationsReader.ReadChunk(VisionTestRows.Blob([rows[0], rows[0]]), [1, 1], digest).Word, Is.EqualTo(VisionAnnotationsWords.FRAMES).Or.EqualTo(VisionAnnotationsWords.PACKAGE_DIGEST));
            Assert.That(VisionAnnotationsReader.ReadChunk(blob, [1, 2], new string('0', 64)).Word, Is.EqualTo(VisionAnnotationsWords.PACKAGE_DIGEST));
        });
    }

    #endregion

    #region Tools

    private static string? Read(string line)
    {
        return VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(line)).Word;
    }

    private static string? Word(VisionAnnotationRow row)
    {
        return Read(VisionTestRows.Line(row));
    }

    #endregion
}
