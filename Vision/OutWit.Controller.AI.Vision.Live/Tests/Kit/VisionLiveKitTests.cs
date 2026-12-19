using System.Text;
using System.Text.Json.Nodes;
using OutWit.Controller.AI.Vision.Live.Expect;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;

namespace OutWit.Controller.AI.Vision.Live.Tests.Kit;

/// <summary>
/// The kit objects-on-plane's own files, held without Blender: its manifest is one the model's reader takes, every run of
/// its expectations is of the form the tool reads, and the counts of each honest run agree with each other. And the
/// drills' claim about a naive liar: boxes moved without their masks are refused by the host's intake (a refusal, which
/// is no answer, never a lie), where the drill build moves masks and boxes together and is taken.
/// </summary>
[TestFixture]
public sealed class VisionLiveKitTests
{
    #region Constants

    private static readonly string[] RUNS = ["preview", "64", "1k", "10k"];

    // The README's row of the model package: 16x12, three objects, its label digest Render's.
    private const string ROW = """{"schema":"render-annotations/1","frame":1,"width":16,"height":12,"status":"ok","layer":"ViewLayer","image":"images/frame_000000001.png","image_sha256":"0cf457e24a479f02fd4d34540389f720f0807dcff92a7562108165b2637ea82f","index":{"integral":true,"values":[0,1,2,3],"background_pixels":144},"objects":[{"pass_index":1,"pixels":12,"box":[1,1,4,3],"rle":"=3900000S4"},{"pass_index":2,"pixels":12,"box":[11,1,3,4],"rle":"U448000g0"},{"pass_index":3,"pixels":24,"box":[3,7,6,4],"rle":"[148000000000]2"}],"label_digest":"46e566427b30ec9a7e52d8aab2b0752ac75d9ab4e81807e848a7ec07aeffd202"}""";

    #endregion

    #region Kit Tests

    [Test]
    public void TheKitsManifestIsOneTheModelTakesTest()
    {
        var reading = VisionManifestReader.Read(File.ReadAllBytes(Kit("manifest.json")));

        Assert.Multiple(() =>
        {
            Assert.That(reading.Word, Is.Null);
            Assert.That(reading.Manifest!.Name, Is.EqualTo("objects-on-plane"));
            Assert.That(reading.Manifest.Categories.Select(category => category.Name), Is.EqualTo(new[] { "mug", "bowl", "plate", "bottle" }));
            Assert.That(reading.Manifest.Instances.Select(instance => instance.PassIndex), Is.EqualTo(Enumerable.Range(1, 10)));
            Assert.That(reading.Manifest.Licence, Is.EqualTo("CC0-1.0"));
        });
    }

    [TestCaseSource(nameof(RUNS))]
    public void EveryRunOfTheKitsExpectationsIsOfTheFormTest(string run)
    {
        var expected = VisionLiveExpected.Parse(File.ReadAllText(Kit("EXPECTED.json")), run, out var error);

        Assert.That(expected, Is.Not.Null, error);
    }

    [TestCase("preview", 32)]
    [TestCase("64", 64)]
    [TestCase("1k", 1000)]
    [TestCase("10k", 10000)]
    public void AnHonestRunsCountsAgreeWithEachOtherTest(string run, int frames)
    {
        var expected = JsonNode.Parse(File.ReadAllText(Kit("EXPECTED.json")))!["runs"]![run]!;
        var categories = expected["categories"]!.AsObject();
        var options = expected["options"]!;
        var batch = options["batchSize"]!.GetValue<int>();

        Assert.Multiple(() =>
        {
            Assert.That(expected["images"]!.GetValue<int>(), Is.EqualTo(frames));
            Assert.That(expected["by_status"]!["ok"]!.GetValue<int>(), Is.EqualTo(frames));
            Assert.That(options["lastFrame"]!.GetValue<int>() - options["firstFrame"]!.GetValue<int>() + 1, Is.EqualTo(frames));
            Assert.That(expected["shards"]!.GetValue<int>(), Is.EqualTo((frames + batch - 1) / batch));
            Assert.That(VisionOptionsRules.Check(new VisionOptionsData
            {
                FirstFrame = 1, LastFrame = frames, SamplingRate = options["samplingRate"]!.GetValue<double>(), BatchSize = batch,
                Preview = options["preview"]!.GetValue<bool>()
            }), Is.Empty, "the run's options are in the controller's ranges");
            foreach (var (name, counts) in categories)
            {
                Assert.That(counts!["frames"]!.GetValue<int>(), Is.LessThanOrEqualTo(frames), name);
                Assert.That(counts["instances"]!.GetValue<int>(), Is.GreaterThanOrEqualTo(counts["frames"]!.GetValue<int>()), name);
                Assert.That(counts["frames"]!.GetValue<int>(), Is.GreaterThanOrEqualTo(frames / 100), $"{name}: present in 1 % of the frames at least, so no alarm");
            }
        });
    }

    #endregion

    #region Naive Shift Tests

    [Test]
    public void ARowAsRenderWritesItIsTakenTest()
    {
        Assert.That(VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(ROW)).Word, Is.Null);
    }

    [Test]
    public void BoxesMovedWithoutTheirMasksAreRefusedTest()
    {
        var parsed = VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(ROW)).Row!;
        var moved = new VisionAnnotationRow
        {
            Frame = parsed.Frame, Width = parsed.Width, Height = parsed.Height, Status = parsed.Status, Layer = parsed.Layer, Image = parsed.Image,
            ImageSha256 = parsed.ImageSha256, Integral = parsed.Integral, Values = parsed.Values, BackgroundPixels = parsed.BackgroundPixels,
            Objects = [.. parsed.Objects.Select(item => new VisionAnnotationObject { PassIndex = item.PassIndex, Pixels = item.Pixels, Box = [item.Box[0] + 3, item.Box[1] + 2, item.Box[2], item.Box[3]], Rle = item.Rle })]
        };
        var row = JsonNode.Parse(ROW)!;
        foreach (var item in row["objects"]!.AsArray())
        {
            item!["box"]![0] = item["box"]![0]!.GetValue<int>() + 3;
            item["box"]![1] = item["box"]![1]!.GetValue<int>() + 2;
        }

        var kept = row.ToJsonString();
        row["label_digest"] = VisionLabelDigest.OfFrame(moved);
        var recomputed = row.ToJsonString();

        Assert.Multiple(() =>
        {
            Assert.That(VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(kept)).Word, Is.EqualTo(VisionAnnotationsWords.BOX), "the digest left as it was");
            Assert.That(VisionAnnotationsReader.ReadLine(Encoding.UTF8.GetBytes(recomputed)).Word, Is.EqualTo(VisionAnnotationsWords.BOX), "the digest made for the moved boxes");
        });
    }

    #endregion

    #region Tools

    private static string Kit(string file)
    {
        return Path.Combine(TestContext.CurrentContext.TestDirectory, "Kit", file);
    }

    #endregion
}
