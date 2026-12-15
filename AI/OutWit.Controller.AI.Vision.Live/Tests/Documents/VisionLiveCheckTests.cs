using System.Text.Json.Nodes;
using OutWit.Controller.AI.Vision.Live.Tests.Mock;
using OutWit.Controller.AI.Vision.Model;

namespace OutWit.Controller.AI.Vision.Live.Tests.Documents;

/// <summary>
/// The check of a run's folder on the golden runs the Vision controller's tests hold byte for byte (written by the
/// controller's own writers from fixed ledgers), on archives written here as Render writes them, and on copies changed to
/// break one rule each: every rule finds what it is for, and nothing else.
/// </summary>
[TestFixture]
public sealed class VisionLiveCheckTests
{
    #region Golden Tests

    [TestCase("clean", 0)]
    [TestCase("refusals", 0)]
    [TestCase("dispute-resolved", 3)]
    [TestCase("dispute-no-majority", 3)]
    [TestCase("structural", 3)]
    [TestCase("unbound", 3)]
    public async Task EveryGoldenRunHoldsAndRaisesItsOwnAlarmsTest(string name, int code)
    {
        var (exit, output) = await VisionLiveConsole.RunAsync(["check", VisionLiveFixtures.Run(name)]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(code));
            Assert.That(output, Does.Contain("agree with each other"));
            Assert.That(output, Does.Not.Contain("DOES NOT HOLD"));
            Assert.That(output, Does.Not.Contain("LEAK"));
        });
    }

    [Test]
    public async Task ADisputeResolvedShowsTheLiesCaughtAndSettledTest()
    {
        var (_, output) = await VisionLiveConsole.RunAsync(["check", VisionLiveFixtures.Run("dispute-resolved")]);

        Assert.That(output, Does.Contain("lies caught (2) and settled by disputes (1 resolved, 0 standing): held"));
    }

    [Test]
    public async Task ADisputeThatStandsIsNoSettlementTest()
    {
        var (_, output) = await VisionLiveConsole.RunAsync(["check", VisionLiveFixtures.Run("dispute-no-majority")]);

        Assert.That(output, Does.Contain("alarms   : disputed"));
    }

    [Test]
    public async Task ARunThatLeftTheResolutionToTheSceneIsHeldAtItsImagesResolutionTest()
    {
        var folder = VisionLiveFixtures.Run("clean", archives: true);
        foreach (var file in new[] { VisionDocumentWords.REPORT_FILE, VisionDocumentWords.PROVENANCE_FILE })
        {
            VisionLiveFixtures.Change(folder, file, document =>
            {
                document["options"]!["resolutionX"] = 0;
                document["options"]!["resolutionY"] = 0;
                if (document["render_options"] is { } render)
                {
                    render["resolutionX"] = 0;
                    render["resolutionY"] = 0;
                }
            });
        }

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0));
            Assert.That(output, Does.Contain("2 checked whole"));
        });
    }

    #endregion

    #region Broken Copies Tests

    [Test]
    public async Task ARunOfVision100IsSaidToBeOneTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        VisionLiveFixtures.Change(folder, VisionDocumentWords.INTEGRITY_FILE, integrity => integrity["schema"] = "vision-integrity/1");
        VisionLiveFixtures.Change(folder, VisionDocumentWords.PROVENANCE_FILE, provenance => provenance["schema"] = "vision-provenance/1");

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(output, Does.Contain("IS vision-integrity/1, WHICH VISION 1.0.0 WROTE: this vision-live reads vision-integrity/2"));
            Assert.That(output, Does.Contain("IS vision-provenance/1, WHICH VISION 1.0.0 WROTE: this vision-live reads vision-provenance/2"));
            Assert.That(output, Does.Not.Contain("DOES NOT HOLD TO"), "it is not held to the schema of another name");
            Assert.That(output, Does.Contain("2 RULE(S) DO NOT HOLD"), "the two names, and no rule that reads what those documents do not have");
        });
    }

    [Test]
    public async Task AFrameBeyondTheToleranceWhoseDigestsDoNotDifferDoesNotHoldTest()
    {
        var folder = VisionLiveFixtures.Run("dispute-resolved");
        VisionLiveFixtures.Change(folder, VisionDocumentWords.INTEGRITY_FILE, integrity => integrity["disputes"]![0]!["frames_beyond_tolerance"]![0] = 2);

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(output, Does.Contain("integrity_frames_beyond"));
        });
    }

    [TestCase("reason", "the recheck round sent chunks and says no reason")]
    [TestCase("chunks", "the recheck round says a reason and sent nothing")]
    public async Task ARecheckRoundThatDoesNotSayWhyItRanDoesNotHoldTest(string member, string why)
    {
        var folder = VisionLiveFixtures.Run("dispute-resolved");
        VisionLiveFixtures.Change(folder, VisionDocumentWords.INTEGRITY_FILE, integrity =>
        {
            var recheck = integrity["fan_outs"]!.AsArray().Single(fanOut => fanOut!["round"]!.GetValue<string>() == VisionRunWords.RECHECK)!;
            if (member == "reason")
                recheck["reason"] = null;
            else
                recheck["chunks"] = 0;
        });

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(output, Does.Contain("integrity_recheck"));
            Assert.That(output, Does.Contain(why));
        });
    }

    [Test]
    public async Task AReportThatCountsOtherFramesDoesNotHoldTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        VisionLiveFixtures.Change(folder, VisionDocumentWords.REPORT_FILE, report => report["frames"]!["by_status"]!["ok"] = 63);

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(output, Does.Contain("report_by_status"));
        });
    }

    [Test]
    public async Task AMissingFrameOfTheRangeDoesNotHoldTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        VisionLiveFixtures.ChangeSamples(folder, lines => [.. lines.Where((_, index) => index != 10)]);

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(output, Does.Contain("samples_range"));
            Assert.That(output, Does.Contain("every frame ok or listed with its word: NOT HELD"));
        });
    }

    [Test]
    public async Task AnAnnotationWhoseAreaIsNotItsMasksDoesNotHoldTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        var coco = Path.Combine(folder, "shard-00000.json");
        var node = JsonNode.Parse(File.ReadAllText(coco))!;
        node["annotations"]![0]!["area"] = node["annotations"]![0]!["area"]!.GetValue<long>() + 1;
        File.WriteAllText(coco, node.ToJsonString());

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(output, Does.Contain("coco_area"));
            Assert.That(output, Does.Contain("coco_sha256"), "the COCO file is no longer the one dataset.json names");
        });
    }

    [Test]
    public async Task AnAlarmTheCountsDoNotCallForDoesNotHoldTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        VisionLiveFixtures.Change(folder, VisionDocumentWords.REPORT_FILE, report => report["alarms"] = new JsonArray("lies"));

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(output, Does.Contain("report_alarms"));
        });
    }

    [Test]
    public async Task ATimeInADocumentIsALeakTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        VisionLiveFixtures.Change(folder, VisionDocumentWords.PROVENANCE_FILE, provenance => provenance["blender"]!["asset_release"] = "built 2026-12-11 13:42");

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(3));
            Assert.That(output, Does.Contain("LEAK: provenance.json $.blender.asset_release: holds a time of a machine"));
            Assert.That(output, Does.Not.Contain("13:42"), "a finding never prints the value");
        });
    }

    [Test]
    public async Task ATemplateOtherThanTheProvenancesDoesNotHoldTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        var template = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"other-{Guid.NewGuid():N}.blend");
        File.WriteAllBytes(template, [1, 2, 3]);

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder, "--template", template]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(output, Does.Contain("provenance_template"));
        });
    }

    #endregion

    #region Archive Tests

    [Test]
    public async Task ArchivesAsRenderWritesThemHoldTest()
    {
        var (exit, output) = await VisionLiveConsole.RunAsync(["check", VisionLiveFixtures.Run("clean", archives: true)]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(0));
            Assert.That(output, Does.Contain("archives           2 of 2 in the folder"));
            Assert.That(output, Does.Contain("2 checked whole"));
        });
    }

    [Test]
    public async Task AnArchiveOtherThanDatasetJsonNamesDoesNotHoldTest()
    {
        var folder = VisionLiveFixtures.Run("clean", archives: true);
        File.AppendAllText(Path.Combine(folder, "shard-00001.zip"), "x");

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(output, Does.Contain("archive_sha256"));
        });
    }

    [Test]
    public async Task ATextChunkInAnImageIsCaughtWholeAndAsALeakTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        VisionLiveFixtures.WriteArchives(folder, index => (index == 1 ? "tEXt" : null, false, false));

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(output, Does.Contain("archive_whole: shard-00001.zip: png_chunk"));
            Assert.That(output, Does.Contain("holds a text chunk, and it holds a time of a machine"));
        });
    }

    [Test]
    public async Task ATextChunkOutsideTheSampleIsStillALeakTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        VisionLiveFixtures.WriteArchives(folder, index => (index == 1 ? "tEXt" : null, false, false));

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder, "--sample", "1"]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(3), "the headers hold; the leak scan reads every PNG's chunks");
            Assert.That(output, Does.Contain("1 checked whole"));
            Assert.That(output, Does.Contain("LEAK: shard-00001.zip images/frame_"));
        });
    }

    [Test]
    public async Task AnEntryWithATimeOrAnExtraFieldDoesNotHoldTest()
    {
        var folder = VisionLiveFixtures.Run("clean");
        VisionLiveFixtures.WriteArchives(folder, index => (null, index == 0, index == 1));

        var (exit, output) = await VisionLiveConsole.RunAsync(["check", folder]);

        Assert.Multiple(() =>
        {
            Assert.That(exit, Is.EqualTo(1));
            Assert.That(output, Does.Contain("archive_entry: shard-00000.zip"));
            Assert.That(output, Does.Contain("archive_entry: shard-00001.zip"));
            Assert.That(output, Does.Contain("holds a time of a machine (its time is not the fixed one Render writes)"));
            Assert.That(output, Does.Contain("carries an extra field"));
        });
    }

    #endregion
}
