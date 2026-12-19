using System.Text.Json;
using OutWit.Controller.AI.Vision.Live.Leaks;
using OutWit.Controller.AI.Vision.Live.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Live.Tests.Leaks;

/// <summary>
/// The rule of what no document, archive or line may hold, and the <c>leaks</c> verb: names from a file, whole words in
/// any case; a node's id; any platform's absolute path; a time of day anywhere and a date anywhere but a COCO file's
/// completion date; a mask's RLE never looked at; and an archive's entries, times, extra fields and PNG chunks.
/// </summary>
[TestFixture]
public sealed class VisionLiveLeaksTests
{
    #region Text Tests

    [TestCase("rendered on Atlas-07", VisionLiveLeaks.NAME)]
    [TestCase("rendered on atlas-07.", VisionLiveLeaks.NAME)]
    [TestCase("node 4f2b1c3a-9d8e-4f7a-b6c5-1e2d3c4b5a69", VisionLiveLeaks.NODE_ID)]
    [TestCase("C:\\Users\\someone\\work", VisionLiveLeaks.PATH)]
    [TestCase("/home/runner/work", VisionLiveLeaks.PATH)]
    [TestCase("/Users/someone/Library", VisionLiveLeaks.PATH)]
    [TestCase("\\\\server\\share\\file", VisionLiveLeaks.PATH)]
    [TestCase("at 13:42", VisionLiveLeaks.TIME)]
    [TestCase("on 2026-12-11", VisionLiveLeaks.TIME)]
    public void ATextOfAMachineIsFoundTest(string text, string kind)
    {
        var leaks = new VisionLiveLeaks(["Atlas-07"]);

        Assert.That(leaks.FindInText(text), Is.EqualTo(kind));
    }

    [TestCase("Atlas-072")]
    [TestCase("vision-dataset/1")]
    [TestCase("images/frame_000000017.png")]
    [TestCase("Blender 5.1.0")]
    [TestCase("TinyEXR.NET 1.3.0")]
    [TestCase("ebc5f942a0b1c2d3e4f5a6b7c8d9e0f1a2b3c4d5e6f708192a3b4c5d6e7f8091")]
    public void AnOrdinaryTextIsNotTest(string text)
    {
        var leaks = new VisionLiveLeaks(["Atlas-07"]);

        Assert.That(leaks.FindInText(text), Is.Null);
    }

    [Test]
    public void TheCompletionDateIsTheOneDateACocoFileMayHoldTest()
    {
        var leaks = new VisionLiveLeaks([]);
        using var allowed = JsonDocument.Parse("""{"info":{"date_created":"2026-12-11","description":"x"}}""");
        using var elsewhere = JsonDocument.Parse("""{"info":{"date_created":"2026-12-11","description":"made 2026-12-11"}}""");

        Assert.Multiple(() =>
        {
            Assert.That(leaks.Find(allowed.RootElement, "shard-00000.json"), Is.Empty);
            Assert.That(leaks.Find(elsewhere.RootElement, "shard-00000.json"), Is.EqualTo(new[] { "shard-00000.json $.info.description: holds a time of a machine" }));
        });
    }

    [Test]
    public void AMasksRleIsNotLookedAtTest()
    {
        var leaks = new VisionLiveLeaks([]);
        using var coco = JsonDocument.Parse("""{"annotations":[{"segmentation":{"size":[12,16],"counts":"C:\\12:34"}}]}""");

        Assert.That(leaks.Find(coco.RootElement, "shard-00000.json"), Is.Empty);
    }

    [Test]
    public void ALineTheToolPrintsOfItsOwnIsAllowedTest()
    {
        var leaks = new VisionLiveLeaks(["Bench-03"]);
        var job = Guid.NewGuid();
        leaks.Allow(job);
        leaks.Allow("C:/runs/vision-1k");

        Assert.Multiple(() =>
        {
            Assert.That(leaks.Find($"VisionDataset submitted: job {job}"), Is.Null);
            Assert.That(leaks.Find("products : C:/runs/vision-1k"), Is.Null);
            Assert.That(leaks.Find("  progress  40 % after 00:12:31"), Is.Null, "the tool's own durations");
            Assert.That(leaks.Find("a fault on Bench-03"), Is.EqualTo(VisionLiveLeaks.NAME));
            Assert.That(leaks.Find($"another job {Guid.NewGuid()}"), Is.EqualTo(VisionLiveLeaks.NODE_ID));
        });
    }

    #endregion

    #region Names File Tests

    [Test]
    public void TheNamesComeFromTheFileAndThisMachineTest()
    {
        var file = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"names-{Guid.NewGuid():N}.txt");
        File.WriteAllText(file, "# the fleet\nAtlas-07\n\n  Bench-03  \natlas-07\n");

        var names = VisionLiveNames.Read(file, "THIS-MACHINE", out var error);

        Assert.Multiple(() =>
        {
            Assert.That(error, Is.Null);
            Assert.That(names, Is.EqualTo(new[] { "Atlas-07", "Bench-03", "THIS-MACHINE" }));
        });
    }

    [Test]
    public async Task TheLeaksVerbNeedsANamesFileTest()
    {
        var (code, output) = await VisionLiveConsole.RunAsync(["leaks", VisionLiveFixtures.Run("clean")]);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(2));
            Assert.That(output, Does.Contain("leaks needs --names <file>"));
        });
    }

    #endregion

    #region Verb Tests

    [Test]
    public async Task AGoldenRunNamesNothingOfAMachineTest()
    {
        var names = Names("Atlas-07", "Bench-03");

        var (code, output) = await VisionLiveConsole.RunAsync(["leaks", VisionLiveFixtures.Run("dispute-resolved", archives: true), "--names", names]);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(0));
            Assert.That(output, Does.Contain("7 document(s) and 2 archive(s) name no machine"));
        });
    }

    [Test]
    public async Task ANameInADocumentIsFoundAndNeverPrintedTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        VisionLiveFixtures.Change(folder, "shard-00001.json", coco => coco["info"]!["description"] = "rendered by Bench-03");

        var (code, output) = await VisionLiveConsole.RunAsync(["leaks", folder, "--names", Names("Bench-03")]);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(3));
            Assert.That(output, Does.Contain("LEAK: shard-00001.json $.info.description: holds a machine's or a user's name"));
            Assert.That(output, Does.Not.Contain("Bench-03"));
        });
    }

    [Test]
    public async Task ThisMachinesNameIsAlwaysLookedForTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        VisionLiveFixtures.Change(folder, "report.json", report => report["name"] = $"made on {VisionLiveConsole.MACHINE}");

        var (code, output) = await VisionLiveConsole.RunAsync(["leaks", folder, "--names", Names()]);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(3));
            Assert.That(output, Does.Contain("LEAK: report.json $.name"));
        });
    }

    [Test]
    public async Task AnArchiveWithATimeAChunkAndAnExtraFieldIsFoundTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        VisionLiveFixtures.WriteArchives(folder, index => index == 0 ? ("tIME", true, false) : ("iTXt", false, true));

        var (code, output) = await VisionLiveConsole.RunAsync(["leaks", folder, "--names", Names()]);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(3));
            Assert.That(output, Does.Contain("shard-00000.zip images/frame_000000001.png: holds a time of a machine (its time is not the fixed one Render writes)"));
            Assert.That(output, Does.Contain("shard-00000.zip images/frame_000000001.png: holds a time of a machine, and it holds a time of a machine"));
            Assert.That(output, Does.Contain("shard-00001.zip images/frame_000000033.png: carries an extra field"));
            Assert.That(output, Does.Contain("shard-00001.zip images/frame_000000033.png: holds a text chunk"));
        });
    }

    #endregion

    #region Tools

    private static string Names(params string[] names)
    {
        var file = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"names-{Guid.NewGuid():N}.txt");
        File.WriteAllLines(file, names);
        return file;
    }

    #endregion
}
