using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Documents;

/// <summary>
/// The cross-document validator of the Model: the documents of every golden run hold together, and a copy changed to
/// break one rule is found by that rule's word and by no other. The engine rig holds every run it writes to it too.
/// </summary>
[TestFixture]
public sealed class VisionDocumentsValidatorTests
{
    #region Sources

    private static IEnumerable<TestCaseData> Runs()
    {
        return VisionGoldenRuns.NAMES.Select(name => new TestCaseData(name).SetName($"{{m}}({name})"));
    }

    #endregion

    #region Golden Tests

    [TestCaseSource(nameof(Runs))]
    public void TheDocumentsOfEveryGoldenRunHoldTogetherTest(string name)
    {
        Assert.That(Check(Documents(name)), Is.Empty);
    }

    [Test]
    public void EveryRuleHasItsOwnWordTest()
    {
        Assert.That(VisionDocumentsValidator.RULES, Is.Unique);
    }

    #endregion

    #region Broken Copies Tests

    [Test]
    public void ARunOfVision100IsSaidToBeOneAndHeldToNothingElseTest()
    {
        // As 1.0.0 wrote them: /1, no recheck round, no reason, no frames beyond the tolerance.
        var documents = Documents(VisionGoldenRuns.DISPUTE_RESOLVED);
        documents.Integrity["schema"] = "vision-integrity/1";
        var fanOuts = documents.Integrity["fan_outs"]!.AsArray();
        fanOuts.Remove(fanOuts.Single(fanOut => fanOut!["round"]!.GetValue<string>() == VisionRunWords.RECHECK));
        foreach (var fanOut in fanOuts)
            fanOut!.AsObject().Remove("reason");
        documents.Integrity["disputes"]![0]!.AsObject().Remove("frames_beyond_tolerance");
        documents.Provenance["schema"] = "vision-provenance/1";

        Assert.That(Check(documents).Select(violation => $"{violation.Rule}: {violation.Detail}"), Is.EqualTo(new[]
        {
            "schema: integrity.json is vision-integrity/1, which Vision 1.0.0 wrote: vision-integrity/2 is read",
            "schema: provenance.json is vision-provenance/1, which Vision 1.0.0 wrote: vision-provenance/2 is read"
        }));
    }

    [Test]
    public void ADocumentOfAnUnknownNameIsFoundWithoutItsTextTest()
    {
        var documents = Documents(VisionGoldenRuns.CLEAN);
        documents.Report["schema"] = "somebody's report";

        Assert.That(Check(documents).Select(violation => $"{violation.Rule}: {violation.Detail}"),
            Is.EqualTo(new[] { "schema: report.json does not name vision-report/1 as its format" }));
    }

    [Test]
    public void AnIntegrityDocumentWithoutTheRecheckRoundIsFoundTest()
    {
        var documents = Documents(VisionGoldenRuns.CLEAN);
        var fanOuts = documents.Integrity["fan_outs"]!.AsArray();
        fanOuts.Remove(fanOuts.Single(fanOut => fanOut!["round"]!.GetValue<string>() == VisionRunWords.RECHECK));

        Assert.That(Rules(Check(documents)), Is.EqualTo(new[] { VisionDocumentsValidator.INTEGRITY_RECHECK }));
    }

    [Test]
    public void AReportThatCountsOtherFramesIsFoundTest()
    {
        var documents = Documents(VisionGoldenRuns.CLEAN);
        documents.Report["frames"]!["by_status"]!["ok"] = 63;

        Assert.That(Rules(Check(documents)), Is.EqualTo(new[] { VisionDocumentsValidator.REPORT_BY_STATUS }));
    }

    [Test]
    public void AFrameMissingFromTheRangeIsFoundTest()
    {
        var documents = Documents(VisionGoldenRuns.CLEAN);
        documents.Samples.RemoveAt(10);

        Assert.That(Rules(Check(documents)), Does.Contain(VisionDocumentsValidator.SAMPLES_RANGE));
    }

    [Test]
    public void AShardNamedAfterSomethingElseIsFoundTest()
    {
        var documents = Documents(VisionGoldenRuns.CLEAN);
        documents.Dataset["shards"]![1]!["images_file"] = "images.zip";

        Assert.That(Rules(Check(documents)), Is.EqualTo(new[] { VisionDocumentsValidator.SHARD_NAMES }));
    }

    [TestCase(VisionRunWords.ALARM_LIES)]
    [TestCase(VisionRunWords.ALARM_CATEGORY_ABSENT)]
    [TestCase(VisionRunWords.ALARM_CATEGORY_RARE)]
    [TestCase(VisionRunWords.ALARM_COUNT_MISMATCH)]
    [TestCase(VisionRunWords.ALARM_BLENDER_VERSIONS)]
    public void AnAlarmTheCountsDoNotCallForIsFoundTest(string alarm)
    {
        var documents = Documents(VisionGoldenRuns.CLEAN);
        documents.Report["alarms"] = new JsonArray(alarm);

        Assert.That(Rules(Check(documents)), Is.EqualTo(new[] { VisionDocumentsValidator.REPORT_ALARMS }));
    }

    [Test]
    public void AnAlarmThatIsNotRaisedIsFoundTest()
    {
        var versions = Documents(VisionGoldenRuns.CLEAN);
        versions.Provenance["blender"]!["versions"] = new JsonArray("Blender 5.1.0", "Blender 5.1.1");
        var absent = Documents(VisionGoldenRuns.CLEAN);
        absent.Report["categories"]![0]!["frames"] = 0;

        Assert.Multiple(() =>
        {
            Assert.That(Rules(Check(versions)), Does.Contain(VisionDocumentsValidator.REPORT_ALARMS), "two versions of Blender");
            Assert.That(Rules(Check(absent)), Does.Contain(VisionDocumentsValidator.REPORT_ALARMS), "a class in no frame");
        });
    }

    [Test]
    public void ADisputeTheCountsDoNotNameIsFoundTest()
    {
        var documents = Documents(VisionGoldenRuns.DISPUTE_RESOLVED);
        documents.Integrity["summary"]!["disputes_resolved"] = 0;

        Assert.That(Rules(Check(documents)), Is.EqualTo(new[] { VisionDocumentsValidator.INTEGRITY_DISPUTES }));
    }

    [Test]
    public void AFrameBeyondTheToleranceWhoseDigestsDoNotDifferIsFoundTest()
    {
        var documents = Documents(VisionGoldenRuns.DISPUTE_RESOLVED);
        documents.Integrity["disputes"]![0]!["frames_beyond_tolerance"]![0] = 2;

        Assert.That(Rules(Check(documents)), Is.EqualTo(new[] { VisionDocumentsValidator.INTEGRITY_FRAMES_BEYOND }));
    }

    [TestCase("reason")]
    [TestCase("chunks")]
    public void ARecheckRoundThatDoesNotSayWhyItRanIsFoundTest(string member)
    {
        var documents = Documents(VisionGoldenRuns.DISPUTE_RESOLVED);
        var recheck = documents.Integrity["fan_outs"]!.AsArray().Single(fanOut => fanOut!["round"]!.GetValue<string>() == VisionRunWords.RECHECK)!;
        if (member == "reason")
            recheck["reason"] = null;
        else
            recheck["chunks"] = 0;

        Assert.That(Rules(Check(documents)), Is.EqualTo(new[] { VisionDocumentsValidator.INTEGRITY_RECHECK }));
    }

    [Test]
    public void ALieThatLeftChunksOnOneCopyWithoutTheRecheckRoundIsFoundTest()
    {
        var documents = Documents(VisionGoldenRuns.CLEAN);
        documents.Integrity["summary"]!["lies"] = 1;
        documents.Report["alarms"] = new JsonArray("lies");

        Assert.That(Rules(Check(documents)), Is.EqualTo(new[] { VisionDocumentsValidator.INTEGRITY_RECHECK }));
    }

    [Test]
    public void AProvenanceOfOtherOptionsIsFoundTest()
    {
        var documents = Documents(VisionGoldenRuns.STRUCTURAL);
        documents.Provenance["render_options"]!["resolutionX"] = 0;

        Assert.That(Rules(Check(documents)), Is.EqualTo(new[] { VisionDocumentsValidator.PROVENANCE_OPTIONS }));
    }

    [Test]
    public void AnInputTheRunWasNotGivenIsFoundTest()
    {
        var documents = Documents(VisionGoldenRuns.CLEAN);
        var template = documents.Provenance["template_sha256"]!.GetValue<string>();
        var violations = VisionDocumentsValidator.Check(Element(documents.Dataset), documents.Samples.Select(Element), Element(documents.Report),
            Element(documents.Integrity), Element(documents.Provenance), template, new string('0', 64));

        Assert.That(Rules(violations), Is.EqualTo(new[] { VisionDocumentsValidator.PROVENANCE_MANIFEST }));
    }

    [Test]
    public void AMissingMemberBreaksItsRuleWithoutAnExceptionTest()
    {
        var documents = Documents(VisionGoldenRuns.CLEAN);
        documents.Integrity.Remove("summary");

        Assert.That(Rules(Check(documents)), Is.Not.Empty.And.All.AnyOf([.. VisionDocumentsValidator.RULES]));
    }

    #endregion

    #region Tools

    private static VisionRunDocuments Documents(string name)
    {
        var bytes = VisionGoldenRuns.Documents(VisionGoldenRuns.Of(name));
        JsonObject Read(string file) => JsonNode.Parse(bytes[file])!.AsObject();
        return new VisionRunDocuments(Read(VisionDocumentWords.DATASET_FILE),
            [.. Encoding.UTF8.GetString(bytes[VisionDocumentWords.SAMPLES_FILE]).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => JsonNode.Parse(line)!)],
            Read(VisionDocumentWords.REPORT_FILE), Read(VisionDocumentWords.INTEGRITY_FILE), Read(VisionDocumentWords.PROVENANCE_FILE));
    }

    private static IReadOnlyList<VisionViolationData> Check(VisionRunDocuments documents)
    {
        return VisionDocumentsValidator.Check(Element(documents.Dataset), documents.Samples.Select(Element), Element(documents.Report), Element(documents.Integrity),
            Element(documents.Provenance));
    }

    private static List<string> Rules(IReadOnlyList<VisionViolationData> violations)
    {
        return [.. violations.Select(violation => violation.Rule).Distinct()];
    }

    private static JsonElement Element(JsonNode node)
    {
        using var document = JsonDocument.Parse(node.ToJsonString());
        return document.RootElement.Clone();
    }

    #endregion

    #region Nested Types

    private sealed record VisionRunDocuments(JsonObject Dataset, List<JsonNode> Samples, JsonObject Report, JsonObject Integrity, JsonObject Provenance);

    #endregion
}
