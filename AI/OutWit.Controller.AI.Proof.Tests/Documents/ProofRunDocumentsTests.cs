using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The documents beside the results and the certificate: the report's heartbeats by the nearest
/// rank, the integrity's alarms as the rows raise them, the provenance's refusal of a run's data
/// that lacks what its mode writes, the capabilities document from the model's constants, and a
/// profile, the check profile's and a replay's.
/// </summary>
[TestFixture]
public sealed class ProofRunDocumentsTests
{
    #region Report Tests

    [Test]
    public void TheHeartbeatsAreGivenByTheNearestRankTest()
    {
        long[] values = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100];

        Assert.Multiple(() =>
        {
            Assert.That(ProofReportWriter.NearestRank(values, 0.5), Is.EqualTo(50));
            Assert.That(ProofReportWriter.NearestRank(values, 0.9), Is.EqualTo(90));
            Assert.That(ProofReportWriter.NearestRank([7], 0.9), Is.EqualTo(7));
            Assert.That(ProofReportWriter.NearestRank([], 0.5), Is.Null);
        });
    }

    [Test]
    public void TheSampleReportCountsItsRowsTest()
    {
        var report = ProofDocumentRun.Parse(Check(ProofDocumentSamples.CheckRows()).Report).GetProperty("check");

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("items").GetProperty("rows").GetInt32(), Is.EqualTo(5));
            Assert.That(report.GetProperty("items").GetProperty("refused_by_code").GetProperty("command_not_allowed").GetInt32(), Is.EqualTo(1));
            Assert.That(report.GetProperty("counted").GetProperty("verified").GetInt32(), Is.EqualTo(1));
            Assert.That(report.GetProperty("verdicts").GetProperty("rejected").GetInt32(), Is.EqualTo(2));
            Assert.That(report.GetProperty("rechecks").GetProperty("agree").GetInt32(), Is.EqualTo(4));
            Assert.That(report.GetProperty("sampled_accepted").EnumerateArray().Select(index => index.GetInt32()), Is.EqualTo(new[] { 0 }), "the one accepted row on one machine's word");
            Assert.That(report.GetProperty("sampled").EnumerateArray().Select(index => index.GetInt32()), Is.EqualTo(new[] { 2, 3, 4 }));
            Assert.That(report.GetProperty("sample_seed").GetString(), Is.EqualTo(ProofDocumentSamples.CheckRun().SampleSeed));
            Assert.That(report.GetProperty("bytes_moved").GetProperty("exports_downloaded").GetInt64(), Is.EqualTo(ProofDocumentSamples.CheckRun().DownloadedBytes));
            Assert.That(report.GetProperty("heartbeats").GetProperty("pool").GetProperty("rows").GetInt32(), Is.EqualTo(3));
            Assert.That(report.GetProperty("heartbeats").GetProperty("fresh").GetProperty("max").GetInt64(), Is.EqualTo(121_044));
            Assert.That(report.GetProperty("axiom_sets")[0].GetProperty("axioms").GetArrayLength(), Is.EqualTo(3));
        });
    }

    [Test]
    public void AReportWithoutTheSeedOfItsSamplesIsNotWrittenTest()
    {
        var run = ProofDocumentSamples.CheckRun();
        run.SampleSeed = "none";
        Assert.That(() => ProofDocumentRun.Check(ProofDocumentSamples.CheckRows(), ProofDocumentSamples.CheckProvenance(), ProofDocumentSamples.CheckLedger(), ProofDocumentSamples.CheckOptions(),
            ProofDocumentSamples.CheckProfile(), run), Throws.TypeOf<ProofDocumentException>().With.Message.Contains("sample_seed"));
    }

    [Test]
    public void ARowOnANativeEvaluationIsSaidNeverToBeVerifiedAndRaisesNoAlarmTest()
    {
        var rows = ProofDocumentSamples.CheckRows();
        rows[0].State.Confirmation = new ProofRowConfirmationData { Result = ProofRunWords.UNAVAILABLE };
        rows[0].Answer!.Axioms = ["Lean.ofReduceBool", "Lean.trustCompiler", "propext"];

        var run = Check(rows);
        var report = ProofDocumentRun.Parse(run.Report);
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("messages").EnumerateArray().Select(message => message.GetString()), Is.EqualTo(new[] { ProofSentences.CONFIRMATION_SCOPE, ProofSentences.NATIVE_ROWS }));
            Assert.That(report.GetProperty("run").GetProperty("confirm").GetProperty("fully_confirmed").GetBoolean(), Is.False);
            Assert.That(report.GetProperty("check").GetProperty("counted").GetProperty("verified").GetInt32(), Is.Zero);
            Assert.That(ProofDocumentRun.Parse(run.Integrity).GetProperty("alarms").GetArrayLength(), Is.Zero, "its run allowed it");
            Assert.That(run.Violations(), Is.Empty);
        });
    }

    [Test]
    public void AnAcceptedRowWithoutAnExportIsWrittenWithoutOneTest()
    {
        var rows = ProofDocumentSamples.CheckRows();
        rows[0].State.Confirmation = new ProofRowConfirmationData { Result = ProofRunWords.UNAVAILABLE };
        rows[0].Answer!.ExportSha256 = null;

        var run = Check(rows);
        Assert.Multiple(() =>
        {
            Assert.That(run.Rows[0].GetProperty("export_sha256").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.RESULTS).IsValid(run.Rows[0]), Is.True);
            Assert.That(ProofDocumentRun.Parse(run.Integrity).GetProperty("alarms").EnumerateArray().Select(alarm => alarm.GetString()), Is.EqualTo(new[] { ProofRunWords.MACHINES_BELOW_TWO }));
            Assert.That(run.Violations(), Is.Empty);
        });

        // One that was to be confirmed has one.
        rows[0].State.Confirmation = new ProofRowConfirmationData { Result = ProofRunWords.NOT_ASKED };
        Assert.That(() => Check(rows), Throws.TypeOf<ProofDocumentException>().With.Message.Contains("export_sha256"));
    }

    #endregion

    #region Integrity Tests

    [TestCase("lies", "lies")]
    [TestCase("unbound", "not_bound")]
    [TestCase("confirmation refused", "accepted_confirmation_refused")]
    [TestCase("confirmation unavailable", "machines_below_two")]
    [TestCase("disputed", "disputed")]
    [TestCase("challenge exports differ", "challenge_export_disagree")]
    [TestCase("a row short", "counts_mismatch")]
    public void TheIntegritysAlarmsAreTheRowsTest(string change, string alarm)
    {
        var rows = ProofDocumentSamples.CheckRows();
        var ledger = ProofDocumentSamples.CheckLedger();
        var provenance = ProofDocumentSamples.CheckProvenance();
        switch (change)
        {
            case "lies":
                ledger.Lies = 1;
                ledger.WithLies = 1;
                break;
            case "unbound":
                rows[3].State.Binding = ProofRunWords.UNBOUND;
                break;
            case "confirmation refused":
                rows[0].State.Confirmation = new ProofRowConfirmationData { Result = ProofRunWords.REFUSED, Code = ProofResultWords.KERNEL_REJECTED, SettledBy = ProofRunWords.COPIES, Copies = 2, Machines = 2 };
                break;
            case "confirmation unavailable":
                rows[0].State.Confirmation = new ProofRowConfirmationData { Result = ProofRunWords.UNAVAILABLE, Copies = 2 };
                break;
            case "disputed":
                rows[2].State.Recheck!.Verdict = "";
                rows[2].State.Dispute = new ProofRowAnswerData { Execution = ProofResultWords.COMPLETED, Path = ProofResultWords.FRESH, Dispute = ProofRunWords.NO_MAJORITY };
                rows[2].Answer = null;
                ledger.Disputes = [new ProofDisputeData { Index = 2, Cause = ProofRunWords.OUTCOMES_DIFFER, Outcome = ProofRunWords.NO_MAJORITY, Copies = 6 }];
                ledger.DisputeCauses = [ProofCountData.Of(ProofRunWords.OUTCOMES_DIFFER, 1)];
                break;
            case "challenge exports differ":
                ledger.ChallengeExportsDisagree = true;
                break;
            case "a row short":
                provenance.Rows = 6;
                break;
        }

        var run = ProofDocumentRun.Check(rows, provenance, ledger, ProofDocumentSamples.CheckOptions(), ProofDocumentSamples.CheckProfile());
        var alarms = ProofDocumentRun.Parse(run.Integrity).GetProperty("alarms").EnumerateArray().Select(word => word.GetString()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(alarms, Does.Contain(alarm));
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.INTEGRITY).IsValid(ProofDocumentRun.Parse(run.Integrity)), Is.True);
            Assert.That(run.Violations().Where(violation => violation.Rule != ProofDocumentsValidator.ROWS), Is.Empty, "the documents agree, but for the row the set's reader read and the results lack");
        });
    }

    #endregion

    #region Provenance Tests

    [Test]
    public void ACheckProvenanceWithoutTheProfilesAssetIsRefusedTest()
    {
        var profile = ProofDocumentSamples.CheckProfile();
        profile.Asset = null;

        Assert.That(() => ProofDocumentRun.Text(stream => ProofProvenanceWriter.WriteCheck(stream, ProofDocumentSamples.CheckProvenance(), new ProofCheckOptionsData(), profile)),
            Throws.TypeOf<ProofDocumentException>().With.Message.Contains("no asset"));
    }

    [Test]
    public void AReplayProvenanceWithoutItsInputsIsRefusedTest()
    {
        var provenance = ProofReplaySamples.Provenance();
        provenance.Challenge = null;
        var certificate = ProofCertificateDocument.Settle(ProofReplaySamples.Data(), ProofReplaySamples.State());

        Assert.That(() => ProofDocumentRun.Text(stream => ProofProvenanceWriter.WriteReplay(stream, provenance, new ProofReplayOptionsData(), certificate)),
            Throws.TypeOf<ProofDocumentException>().With.Message.Contains("inputs.challenge"));
    }

    #endregion

    #region Capabilities and Profile Tests

    [Test]
    public void TheCapabilitiesAreTheModelsConstantsTest()
    {
        var capabilities = ProofDocumentSamples.Capabilities();
        var written = ProofDocumentRun.Text(stream => ProofCapabilitiesWriter.Write(stream, capabilities));
        capabilities.Pool = new ProofPoolData { Nodes = 5, WithProfile = [new ProofCountData { Name = ProofCheckOptionsRules.DEFAULT_PROFILE, Count = 4 }], WithCapFree = [new ProofCountData { Name = "kit", Count = 5 }] };
        var pooled = ProofDocumentRun.Text(stream => ProofCapabilitiesWriter.Write(stream, capabilities));
        var document = ProofDocumentRun.Parse(written);
        var schema = ProofDocumentRun.Schema(ProofDocumentWords.CAPABILITIES);

        Assert.Multiple(() =>
        {
            Assert.That(schema.IsValid(document), Is.True, written);
            Assert.That(schema.IsValid(ProofDocumentRun.Parse(pooled)), Is.True, pooled);
            Assert.That(document.GetProperty("defaults").GetProperty("check").GetProperty("max_heartbeats").GetInt64(), Is.EqualTo(ProofCheckOptionsRules.DEFAULT_MAX_HEARTBEATS));
            Assert.That(document.GetProperty("defaults").GetProperty("check").GetProperty("recheck_rate").GetDouble(), Is.EqualTo(ProofCheckOptionsRules.DEFAULT_RECHECK_RATE));
            Assert.That(document.GetProperty("ceilings").GetProperty("replay").GetProperty("memory_cap_mb").GetInt32(), Is.EqualTo(ProofReplayOptionsRules.MAX_MEMORY_CAP_MB));
            Assert.That(document.GetProperty("limits").GetProperty("items").GetProperty("rows").GetInt32(), Is.EqualTo(ProofInputLimits.ITEMS));
            Assert.That(document.GetProperty("trusted_machines").GetString(), Is.EqualTo(ProofSentences.TRUSTED_MACHINES));
            Assert.That(document.GetProperty("pool").ValueKind, Is.EqualTo(JsonValueKind.Null), "no pool when the server cannot say");
        });
    }

    [Test]
    public void AProfileIsTakenByItsSchemaWithItsAssetAndWithoutTest()
    {
        var check = ProofDocumentSamples.CheckProfile();
        var replay = ProofDocumentSamples.CheckProfile();
        replay.Asset = null;
        replay.ReproducedFromSource = false;
        var schema = ProofDocumentRun.Schema(ProofDocumentWords.PROFILE);

        Assert.Multiple(() =>
        {
            foreach (var profile in new[] { check, replay })
            {
                var text = ProofDocumentRun.Text(stream => ProofProfileWriter.Write(stream, profile));
                Assert.That(schema.IsValid(ProofDocumentRun.Parse(text)), Is.True, text);
            }
        });
    }

    #endregion

    #region Tools

    private static ProofDocumentRun.CheckDocuments Check(List<ProofResultsRowData> rows)
    {
        return ProofDocumentRun.Check(rows, ProofDocumentSamples.CheckProvenance(), ProofDocumentSamples.CheckLedger(), ProofDocumentSamples.CheckOptions(),
            ProofDocumentSamples.CheckProfile());
    }

    #endregion
}
