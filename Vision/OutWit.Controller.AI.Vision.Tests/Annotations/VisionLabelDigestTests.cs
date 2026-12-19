using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Annotations;

/// <summary>
/// The label digest gives Render's digest bit for bit: on every golden row of Render's fixtures (each
/// digest Python computed from the EXR with OpenEXR, numpy and pycocotools), on the README's example
/// row and its package digest, on the rows of the tolerance vectors (each digest Python's
/// <c>json.dumps</c> gave), and on a mask whose RLE holds a backslash, the one character of the RLE's
/// alphabet JSON escapes. The image, the layer and the status are never in it; the frame is.
/// </summary>
[TestFixture]
public sealed class VisionLabelDigestTests
{
    #region Render Tests

    [Test]
    public void EveryGoldenRowOfRenderGivesItsDigestTest()
    {
        using var golden = JsonDocument.Parse(VisionTestPaths.Read($"{VisionTestPaths.RENDER_FIXTURES}/golden.json"));
        var checkedRows = 0;

        Assert.Multiple(() =>
        {
            foreach (var item in golden.RootElement.EnumerateArray())
            {
                if (!item.TryGetProperty("row", out var row))
                    continue;

                var reading = VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(VisionTestRows.LineOfGolden(row)));
                Assert.That(reading.Word, Is.Null, item.GetProperty("file").GetString());
                if (reading.Row == null)
                    continue;

                checkedRows++;
                Assert.That(VisionLabelDigest.OfFrame(reading.Row), Is.EqualTo(row.GetProperty("label_digest").GetString()), item.GetProperty("file").GetString());
            }
        });

        Assert.That(checkedRows, Is.EqualTo(10), "the three platforms' rig frame, the V0 frame and the crafted frames with rows");
    }

    [Test]
    public void TheReadmeExampleOfRenderGivesItsDigestsTest()
    {
        // Render's README row: a 4x3 frame, object 1 in the first column, object 7 in the last column's two lower rows.
        var row = new VisionAnnotationRow
        {
            Frame = 17, Width = 4, Height = 3, Status = "ok", Integral = true, Values = [0, 1, 7], BackgroundPixels = 7,
            Objects =
            [
                new VisionAnnotationObject { PassIndex = 1, Pixels = 3, Box = [0, 0, 1, 3], Rle = "039" },
                new VisionAnnotationObject { PassIndex = 7, Pixels = 2, Box = [3, 1, 1, 2], Rle = ":2" }
            ]
        };

        Assert.Multiple(() =>
        {
            Assert.That(VisionLabelDigest.CanonicalText(row), Is.EqualTo(
                "{\"frame\":17,\"width\":4,\"height\":3,\"index\":{\"integral\":true,\"values\":[0,1,7],\"background_pixels\":7}," +
                "\"objects\":[{\"pass_index\":1,\"pixels\":3,\"box\":[0,0,1,3],\"rle\":\"039\"},{\"pass_index\":7,\"pixels\":2,\"box\":[3,1,1,2],\"rle\":\":2\"}]}"));
            Assert.That(VisionLabelDigest.OfFrame(row), Is.EqualTo("ebc5f94243a4444f636aa37d754c9dcade7aa6006e85cac6c3048f48ed561f90"));
            Assert.That(VisionLabelDigest.OfPackage([VisionLabelDigest.OfFrame(row)]), Is.EqualTo("f98868da644e41b40cc2c61987ca247382078210302ee5c1ab282d2a9b71d7fc"));
        });
    }

    [Test]
    public void EveryRowOfThePythonVectorsGivesItsDigestTest()
    {
        var rows = 0;
        Assert.Multiple(() =>
        {
            foreach (var pair in VisionToleranceVectors.Read())
            {
                foreach (var line in new[] { pair.A, pair.B })
                {
                    var reading = VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(line));
                    Assert.That(reading.Word, Is.Null, pair.Name);
                    using var document = JsonDocument.Parse(line);
                    Assert.That(reading.Row == null ? null : VisionLabelDigest.OfFrame(reading.Row), Is.EqualTo(document.RootElement.GetProperty("label_digest").GetString()), pair.Name);
                    rows++;
                }
            }
        });

        Assert.That(rows, Is.GreaterThanOrEqualTo(30));
    }

    #endregion

    #region Canonical Tests

    [Test]
    public void ABackslashOfTheRleIsWrittenAsTwoTest()
    {
        // A 1x50 frame whose object is its last six pixels: pycocotools writes the runs [44, 6] as "\16".
        var labels = new int[50];
        labels.AsSpan(44).Fill(1);
        var row = VisionTestRows.Ok(1, 1, 50, labels);

        Assert.Multiple(() =>
        {
            Assert.That(row.Objects.Single().Rle, Is.EqualTo("\\16"));
            Assert.That(VisionLabelDigest.CanonicalText(row), Does.EndWith("\"rle\":\"\\\\16\"}]}"));
        });
    }

    [Test]
    public void TheFrameDigestIsTheShaOfTheCanonicalTextTest()
    {
        var row = VisionTestRows.Ok(3, 4, 3, [1, 0, 0, 0, 1, 0, 0, 7, 1, 0, 0, 7]);
        var expected = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(VisionLabelDigest.CanonicalText(row))));

        Assert.That(VisionLabelDigest.OfFrame(row), Is.EqualTo(expected));
    }

    [Test]
    public void ThePackageDigestIsTheShaOfTheFrameDigestsEachEndedByALineFeedTest()
    {
        var digests = new[] { new string('a', 64), new string('b', 64) };
        var expected = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(digests[0] + "\n" + digests[1] + "\n")));

        Assert.That(VisionLabelDigest.OfPackage(digests), Is.EqualTo(expected));
    }

    [Test]
    public void NeitherTheImageNorTheLayerNorTheStatusMovesTheDigestButTheFrameDoesTest()
    {
        var row = VisionTestRows.Ok(3, 4, 3, [1, 0, 0, 0, 1, 0, 0, 7, 1, 0, 0, 7]);
        var other = new VisionAnnotationRow
        {
            Frame = 3, Width = 4, Height = 3, Status = "image_invalid", Layer = "Another", Image = null, ImageSha256 = null, Integral = true,
            Values = row.Values, BackgroundPixels = row.BackgroundPixels, Objects = row.Objects
        };
        var moved = new VisionAnnotationRow
        {
            Frame = 4, Width = 4, Height = 3, Status = "ok", Integral = true, Values = row.Values, BackgroundPixels = row.BackgroundPixels, Objects = row.Objects
        };

        Assert.Multiple(() =>
        {
            Assert.That(VisionLabelDigest.OfFrame(other), Is.EqualTo(VisionLabelDigest.OfFrame(row)));
            Assert.That(VisionLabelDigest.OfFrame(moved), Is.Not.EqualTo(VisionLabelDigest.OfFrame(row)));
        });
    }

    #endregion
}
