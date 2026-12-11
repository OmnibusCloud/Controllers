using System.Text;
using System.Text.Json;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Mock;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// Real rows of <c>Render.FrameBatch.Annotated</c> from three platforms (<c>cross-platform-rows.jsonl</c>): frames 5 and
/// 33 of the Blender workflow's rig of 22 labelled objects at 256x256, as Linux, Windows and macOS rendered and labelled
/// them, the two frames of that run whose labels are not the same bits on every platform.
/// <list type="bullet">
/// <item>every row is byte for byte what Render's own writer writes for the labels its masks hold: the RLE, the pixel
/// counts, the boxes, the values, the background and the label digest;</item>
/// <item>Linux and Windows label each frame alike (one digest); macOS labels it one pixel apart, on an object's
/// boundary in both copies: one object's pixel count off by one, every box the same; the images differ on every
/// platform.</item>
/// </list>
/// Vision's tolerance vectors hold the same pairs to the tolerance rule (<c>annotations.compare_rows</c>).
/// </summary>
[TestFixture]
public sealed class RenderCrossPlatformRowsTests
{
    #region Constants

    private const string FILE = "cross-platform-rows.jsonl";

    private const string LINUX = "linux";

    private const string WINDOWS = "windows";

    private const string MACOS = "macos";

    #endregion

    #region Row Tests

    [Test]
    public void EveryRowIsWhatRendersWriterWritesForItsLabelsTest()
    {
        var rows = Rows();
        Assert.That(rows, Has.Count.EqualTo(6), "frames 5 and 33 on three platforms");

        Assert.Multiple(() =>
        {
            foreach (var ((frame, platform), line) in rows)
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                var width = root.GetProperty("width").GetInt32();
                var height = root.GetProperty("height").GetInt32();
                var labels = Labels(root);

                var background = labels.LongCount(value => value == 0);
                var values = labels.Distinct().Order().Select(value => (int)value).ToList();
                var written = new RenderAnnotationRow
                {
                    Frame = frame,
                    Width = width,
                    Height = height,
                    Status = RenderAnnotationStatus.OK,
                    Layer = root.GetProperty("layer").GetString(),
                    Image = RenderImageArchive.EntryName(frame),
                    ImageSha256 = root.GetProperty("image_sha256").GetString(),
                    Integral = true,
                    Values = values,
                    BackgroundPixels = background,
                    Objects = RenderRle.Encode(labels, width, height)
                };

                Assert.That(Encoding.UTF8.GetString(RenderAnnotationsWriter.Serialize(written)), Is.EqualTo(line + "\n"), $"frame {frame} on {platform}");
                Assert.That(RenderLabelDigest.OfFrame(written), Is.EqualTo(root.GetProperty("label_digest").GetString()), $"frame {frame} on {platform}");
            }
        });
    }

    #endregion

    #region Platform Tests

    [TestCase(5, 216, 157, 4, 0)]
    [TestCase(33, 93, 133, 0, 1)]
    public void MacOsLabelsTheFrameOnePixelApartOnABoundaryTest(int frame, int x, int y, int linuxLabel, int macLabel)
    {
        var rows = Rows();
        using var linux = JsonDocument.Parse(rows[(frame, LINUX)]);
        using var windows = JsonDocument.Parse(rows[(frame, WINDOWS)]);
        using var mac = JsonDocument.Parse(rows[(frame, MACOS)]);
        var width = linux.RootElement.GetProperty("width").GetInt32();
        var height = linux.RootElement.GetProperty("height").GetInt32();
        var a = Labels(linux.RootElement);
        var b = Labels(mac.RootElement);

        var differ = Enumerable.Range(0, a.Length).Where(i => a[i] != b[i]).ToList();
        var objectsA = Objects(linux.RootElement);
        var objectsB = Objects(mac.RootElement);

        Assert.Multiple(() =>
        {
            Assert.That(Labels(windows.RootElement), Is.EqualTo(a), "Linux and Windows label the frame alike");
            Assert.That(Digest(windows), Is.EqualTo(Digest(linux)));
            Assert.That(Digest(mac), Is.Not.EqualTo(Digest(linux)));
            Assert.That(new[] { Image(linux), Image(windows), Image(mac) }.Distinct().Count(), Is.EqualTo(3), "the images differ on every platform");

            Assert.That(differ, Is.EqualTo(new[] { y * width + x }), "one pixel apart");
            Assert.That((a[y * width + x], b[y * width + x]), Is.EqualTo(((float)linuxLabel, (float)macLabel)));
            Assert.That(OnBoundary(a, width, height, x, y), Is.True, "on a boundary in the Linux copy");
            Assert.That(OnBoundary(b, width, height, x, y), Is.True, "on a boundary in the macOS copy");

            Assert.That(objectsB.Keys, Is.EquivalentTo(objectsA.Keys), "the same objects");
            foreach (var (value, (pixels, box)) in objectsA)
            {
                var changed = value == linuxLabel || value == macLabel;
                Assert.That(Math.Abs(objectsB[value].Pixels - pixels), Is.EqualTo(changed ? 1 : 0), $"object {value}: its pixel count");
                Assert.That(objectsB[value].Box, Is.EqualTo(box), $"object {value}: its box");
            }
        });
    }

    #endregion

    #region Tools

    /// <summary>Every row of the fixture, by frame and platform: the row's line as Render wrote it, without its line feed.</summary>
    private static Dictionary<(int Frame, string Platform), string> Rows()
    {
        var rows = new Dictionary<(int, string), string>();
        foreach (var line in Encoding.UTF8.GetString(RenderAnnotationFixtures.Read(FILE)).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            rows.Add((root.GetProperty("frame").GetInt32(), root.GetProperty("platform").GetString()!), root.GetProperty("row").GetString()!);
        }

        return rows;
    }

    /// <summary>A row's label image, row-major from the top: each pixel its object's value, 0 the background, from the objects' masks.</summary>
    private static float[] Labels(JsonElement row)
    {
        var width = row.GetProperty("width").GetInt32();
        var height = row.GetProperty("height").GetInt32();
        var labels = new float[width * height];
        foreach (var item in row.GetProperty("objects").EnumerateArray())
        {
            var value = item.GetProperty("pass_index").GetInt32();
            long position = 0;
            var inside = false;
            foreach (var run in Runs(item.GetProperty("rle").GetString()!))
            {
                if (inside)
                {
                    // Column-major: down each column, the columns left to right.
                    for (var i = position; i < position + run; i++)
                        labels[(int)(i % height) * width + (int)(i / height)] = value;
                }

                position += run;
                inside = !inside;
            }

            Assert.That(position, Is.EqualTo((long)width * height), $"object {value}: the runs cover the frame");
        }

        return labels;
    }

    /// <summary>The runs of COCO's compressed RLE string, as pycocotools reads it (<c>rleFrString</c>).</summary>
    private static List<long> Runs(string counts)
    {
        var runs = new List<long>();
        var at = 0;
        while (at < counts.Length)
        {
            long run = 0;
            var group = 0;
            var more = true;
            while (more)
            {
                var c = counts[at] - 48;
                run |= (long)(c & 0x1F) << (5 * group);
                more = (c & 0x20) != 0;
                at++;
                group++;
                if (!more && (c & 0x10) != 0)
                    run |= -1L << (5 * group);
            }

            if (runs.Count > 2)
                run += runs[^2];
            runs.Add(run);
        }

        return runs;
    }

    private static Dictionary<int, (long Pixels, int[] Box)> Objects(JsonElement row)
    {
        return row.GetProperty("objects").EnumerateArray().ToDictionary(item => item.GetProperty("pass_index").GetInt32(),
            item => (item.GetProperty("pixels").GetInt64(), item.GetProperty("box").EnumerateArray().Select(coordinate => coordinate.GetInt32()).ToArray()));
    }

    /// <summary>Whether a pixel has a 4-neighbour of another value (the frame's edge counts as the same), as annotations.boundary says.</summary>
    private static bool OnBoundary(float[] labels, int width, int height, int x, int y)
    {
        var value = labels[y * width + x];
        return (x > 0 && labels[y * width + x - 1] != value) || (x < width - 1 && labels[y * width + x + 1] != value)
               || (y > 0 && labels[(y - 1) * width + x] != value) || (y < height - 1 && labels[(y + 1) * width + x] != value);
    }

    private static string Digest(JsonDocument row)
    {
        return row.RootElement.GetProperty("label_digest").GetString()!;
    }

    private static string Image(JsonDocument row)
    {
        return row.RootElement.GetProperty("image_sha256").GetString()!;
    }

    #endregion
}
