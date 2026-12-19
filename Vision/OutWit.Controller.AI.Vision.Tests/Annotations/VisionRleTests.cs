using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Annotations;

/// <summary>
/// The RLE decoder held to pycocotools 2.0.11 on Render's corpus (<c>rle-pycocotools.zip</c>: empty and
/// full masks, single pixels at the corners, borders, holes, checkerboards, odd and degenerate sizes,
/// random shapes, many objects with values up to 32,767, the object index of real frames): every
/// string decodes to the mask it was made of, with pycocotools' pixel count and box, and encodes back
/// to itself. A string pycocotools' encoder could not have written for the frame is refused.
/// </summary>
[TestFixture]
public sealed class VisionRleTests
{
    #region Corpus Tests

    [Test]
    public void EveryStringOfTheCorpusDecodesToItsMaskWithPycocotoolsCountAndBoxTest()
    {
        var differences = new List<string>();
        var masks = 0;
        var cases = Cases();

        foreach (var (source, kind, width, height, data, objects) in cases)
        {
            // The image the masks must give back, column-major: a label a pixel.
            var expected = new int[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var value = kind == "mask"
                        ? (data[y * width + x] != 0 ? 1 : 0)
                        : (int)MemoryMarshal.Cast<byte, float>(data.AsSpan())[y * width + x];
                    expected[x * height + y] = value;
                }
            }

            var painted = new int[width * height];
            foreach (var item in objects.EnumerateArray())
            {
                masks++;
                var value = (int)item.GetProperty("value").GetDouble();
                var counts = item.GetProperty("counts").GetString()!;
                var box = item.GetProperty("box").EnumerateArray().Select(number => number.GetInt32()).ToArray();
                if (!VisionRle.TryDecode(counts, width, height, out var runs))
                {
                    differences.Add($"{source} value {value}: refused");
                    continue;
                }

                if (VisionRle.PixelsOf(runs) != item.GetProperty("pixels").GetInt64() || !VisionRle.BoxOf(runs, height).SequenceEqual(box)
                    || VisionRle.Encode(runs) != counts)
                    differences.Add($"{source} value {value}: pixels, box or string");

                VisionRle.Paint(runs, value, painted);
            }

            if (!painted.AsSpan().SequenceEqual(expected))
                differences.Add($"{source}: the masks do not give the image back");
        }

        Assert.Multiple(() =>
        {
            Assert.That(cases, Has.Count.GreaterThanOrEqualTo(250), "the whole corpus is read");
            Assert.That(masks, Is.GreaterThanOrEqualTo(900));
            Assert.That(differences, Is.Empty);
        });
    }

    #endregion

    #region Decoding Tests

    [Test]
    public void TheStringsOfRendersTestsDecodeAsPycocotoolsSaysTest()
    {
        Assert.Multiple(() =>
        {
            // 3 wide, 2 high: the top-right pixel and the whole bottom row.
            Assert.That(VisionRle.TryDecode("1112", 3, 2, out var runs), Is.True);
            Assert.That(runs, Is.EqualTo(new uint[] { 1, 1, 1, 3 }));
            Assert.That(VisionRle.BoxOf(runs, 2), Is.EqualTo(new[] { 0, 0, 3, 2 }));
            Assert.That(VisionRle.TryDecode("013", 2, 2, out runs), Is.True);
            Assert.That(runs, Is.EqualTo(new uint[] { 0, 1, 3 }));
            Assert.That(VisionRle.TryDecode("0PPPP1", 1024, 1024, out runs), Is.True, "a full 1024x1024 frame");
            Assert.That(VisionRle.PixelsOf(runs), Is.EqualTo(1024 * 1024));
        });
    }

    [Test]
    public void AStringTheEncoderCouldNotHaveWrittenIsRefusedTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(VisionRle.TryDecode("", 2, 2, out _), Is.False, "nothing");
            Assert.That(VisionRle.TryDecode("4", 2, 2, out _), Is.True, "the empty mask of four pixels");
            Assert.That(VisionRle.TryDecode("5", 2, 2, out _), Is.False, "runs past the frame");
            Assert.That(VisionRle.TryDecode("3", 2, 2, out _), Is.False, "runs short of the frame");
            Assert.That(VisionRle.TryDecode("p", 2, 2, out _), Is.False, "a character past the alphabet");
            Assert.That(VisionRle.TryDecode("/", 2, 2, out _), Is.False, "a character before it");
            Assert.That(VisionRle.TryDecode("P", 2, 2, out _), Is.False, "a group cut short");
            Assert.That(VisionRle.TryDecode("1003", 2, 2, out _), Is.False, "an empty run that is not the first");
            Assert.That(VisionRle.TryDecode("13", 2, 2, out _), Is.True, "runs 1 and 3");
            Assert.That(VisionRle.TryDecode("Q03", 2, 2, out _), Is.False, "the same runs with the first written in two groups: not the encoder's string");
        });
    }

    [Test]
    public void AnEncodedMaskDecodesBackTest()
    {
        bool[] mask = [false, true, true, false, false, true, true, true, false];
        var runs = VisionRle.RunsOf(mask);
        var counts = VisionRle.Encode(runs);

        Assert.Multiple(() =>
        {
            Assert.That(runs, Is.EqualTo(new uint[] { 1, 2, 2, 3, 1 }));
            Assert.That(VisionRle.TryDecode(counts, 3, 3, out var back), Is.True);
            Assert.That(back, Is.EqualTo(runs));
            Assert.That(VisionRle.RunsOf([true, true]), Is.EqualTo(new uint[] { 0, 2 }), "a mask that starts with the object has an empty first run");
        });
    }

    #endregion

    #region Tools

    /// <summary>Render's RLE corpus: each mask or index image with pycocotools' objects for it.</summary>
    private static List<(string Source, string Kind, int Width, int Height, byte[] Data, JsonElement Objects)> Cases()
    {
        var cases = new List<(string, string, int, int, byte[], JsonElement)>();
        using var archive = new ZipArchive(new MemoryStream(VisionTestPaths.Read($"{VisionTestPaths.RENDER_FIXTURES}/rle-pycocotools.zip")), ZipArchiveMode.Read);
        using var reader = new StreamReader(archive.GetEntry("expected.jsonl")!.Open());
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0)
                continue;

            using var row = JsonDocument.Parse(line);
            var root = row.RootElement;
            var source = root.GetProperty("source").GetString()!;
            using var data = new MemoryStream();
            using (var stream = archive.GetEntry("masks/" + source)!.Open())
                stream.CopyTo(data);

            cases.Add((source, root.GetProperty("kind").GetString()!, root.GetProperty("width").GetInt32(), root.GetProperty("height").GetInt32(), data.ToArray(),
                root.GetProperty("objects").Clone()));
        }

        return cases;
    }

    #endregion
}
