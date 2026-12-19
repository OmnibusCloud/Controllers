using System.Text.Json;
using System.Text.Json.Nodes;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The semantic validator's rules, each with a document broken on purpose: the honest documents of
/// the sample check run and of the PFR replay pass, and each break is found by the rule that names
/// it. A document of another shape is reported, never thrown on.
/// </summary>
[TestFixture]
public sealed class ProofDocumentsValidatorTests
{
    #region Check Tests

    [Test]
    public void TheHonestDocumentsOfBothModesPassTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Check().Violations(), Is.Empty, "check");
            Assert.That(ProofCertificateWriterTests.Replay(ProofReplaySamples.State()).Violations(), Is.Empty, "replay");
        });
    }

    [TestCase("a status counted once more", ProofDocumentsValidator.REPORT_COUNTS)]
    [TestCase("a verified acceptance whose confirmation was refused", ProofDocumentsValidator.VERIFIED_UNCONFIRMED)]
    [TestCase("counted otherwise than the confirmation says", ProofDocumentsValidator.COUNTED)]
    [TestCase("fully confirmed while a row was not", ProofDocumentsValidator.FULLY_CONFIRMED)]
    [TestCase("the alarm of a refused confirmation missing", ProofDocumentsValidator.ALARMS_ROWS)]
    [TestCase("a disputed alarm without a dispute", ProofDocumentsValidator.ALARMS_ROWS)]
    [TestCase("the report's binding not the integrity's", ProofDocumentsValidator.BINDING)]
    [TestCase("not bound while bound", ProofDocumentsValidator.BINDING)]
    [TestCase("the provenance read another number of rows", ProofDocumentsValidator.ROWS)]
    [TestCase("rows out of order", ProofDocumentsValidator.ROWS)]
    [TestCase("truncated without a cut", ProofDocumentsValidator.ROWS)]
    [TestCase("a re-checked row not sampled", ProofDocumentsValidator.REPORT_COUNTS)]
    [TestCase("a message that names a path", ProofDocumentsValidator.MESSAGE_PATH)]
    [TestCase("a count missing", ProofDocumentsValidator.UNREADABLE)]
    [TestCase("a seed that is none", ProofDocumentsValidator.UNREADABLE)]
    [TestCase("a sample the seed does not choose", ProofDocumentsValidator.SAMPLE)]
    [TestCase("another rate than the sample's", ProofDocumentsValidator.SAMPLE)]
    [TestCase("not asked in a run that confirms all", ProofDocumentsValidator.SAMPLE)]
    [TestCase("a sample of confirmations the seed does not choose", ProofDocumentsValidator.SAMPLE)]
    [TestCase("an accepted row sampled that the seed does not choose", ProofDocumentsValidator.SAMPLE)]
    [TestCase("a re-check for another reason than the report's", ProofDocumentsValidator.SAMPLE)]
    [TestCase("a row both sampled and re-checked for its export", ProofDocumentsValidator.SAMPLE)]
    [TestCase("an accepted re-checked row listed nowhere", ProofDocumentsValidator.REPORT_COUNTS)]
    [TestCase("a dispute of no row", ProofDocumentsValidator.INTEGRITY_ROWS)]
    [TestCase("a dispute the row does not know of", ProofDocumentsValidator.INTEGRITY_ROWS)]
    [TestCase("a dispute that is not counted", ProofDocumentsValidator.INTEGRITY_ROWS)]
    [TestCase("a row three machines settled that is not listed", ProofDocumentsValidator.INTEGRITY_ROWS)]
    [TestCase("a row on one machine's word not counted", ProofDocumentsValidator.INTEGRITY_ROWS)]
    [TestCase("a native row confirmed", ProofDocumentsValidator.VERIFIED_UNCONFIRMED)]
    [TestCase("a native row without its sentence", ProofDocumentsValidator.SENTENCES)]
    [TestCase("a confirmation of one machine without its alarm", ProofDocumentsValidator.ALARMS_ROWS)]
    public void ABrokenCheckRunIsFoundByItsRuleTest(string broken, string rule)
    {
        var run = Check();
        var rows = run.Results.Select(row => JsonNode.Parse(row)!.AsObject()).ToList();
        var report = JsonNode.Parse(run.Report)!.AsObject();
        var integrity = JsonNode.Parse(run.Integrity)!.AsObject();
        var provenance = JsonNode.Parse(run.Provenance)!.AsObject();

        switch (broken)
        {
            case "a status counted once more":
                report["check"]!["statuses"]!["ok"] = report["check"]!["statuses"]!["ok"]!.GetValue<int>() + 1;
                break;
            case "a verified acceptance whose confirmation was refused":
                rows[0]["confirmation"]!["result"] = "refused";
                rows[0]["confirmation"]!["code"] = "statement_mismatch";
                break;
            case "counted otherwise than the confirmation says":
                rows[0]["counted"] = "unverified";
                break;
            case "fully confirmed while a row was not":
                report["run"]!["confirm"]!["fully_confirmed"] = false;
                break;
            case "the alarm of a refused confirmation missing":
                rows[0]["confirmation"]!["result"] = "refused";
                rows[0]["counted"] = "unverified";
                break;
            case "a disputed alarm without a dispute":
                integrity["alarms"] = new JsonArray("disputed");
                break;
            case "the report's binding not the integrity's":
                report["run"]!["binding"] = "unbound";
                break;
            case "not bound while bound":
                integrity["alarms"] = new JsonArray("not_bound");
                break;
            case "the provenance read another number of rows":
                provenance["inputs"]!["rows"] = 6;
                break;
            case "rows out of order":
                (rows[1], rows[2]) = (rows[2], rows[1]);
                break;
            case "truncated without a cut":
                report["check"]!["truncated"] = true;
                break;
            case "a re-checked row not sampled":
                report["check"]!["sampled"] = new JsonArray();
                break;
            case "a message that names a path":
                rows[2]["error"]!["message"] = "error in /home/alice/items/Item.lean";
                break;
            case "a count missing":
                report["check"]!.AsObject().Remove("verdicts");
                break;
            case "a seed that is none":
                report["check"]!["sample_seed"] = "0042";
                break;
            case "a sample the seed does not choose":
                report["check"]!["sampled"] = new JsonArray(3, 2, 4);
                break;
            case "another rate than the sample's":
                report["run"]!["options"]!["recheck_rate"] = 0;
                break;
            case "not asked in a run that confirms all":
                rows[0]["confirmation"]!["result"] = "not_asked";
                break;
            case "a sample of confirmations the seed does not choose":
                report["run"]!["options"]!["confirm"] = "sample";
                report["run"]!["options"]!["confirm_rate"] = 0;
                break;
            case "an accepted row sampled that the seed does not choose":
                report["check"]!["sampled_accepted"] = new JsonArray(0, 3);
                break;
            case "a re-check for another reason than the report's":
                rows[0]["recheck"]!["reason"] = ProofRunWords.SHARED_EXPORT;
                break;
            case "a row both sampled and re-checked for its export":
                report["check"]!["shared_exports"] = new JsonArray(0);
                break;
            case "an accepted re-checked row listed nowhere":
                report["check"]!["sampled_accepted"] = new JsonArray();
                break;
            case "a dispute of no row":
                integrity["disputes"] = new JsonArray(Dispute(7, "resolved"));
                break;
            case "a dispute the row does not know of":
                integrity["disputes"] = new JsonArray(Dispute(3, "resolved"));
                break;
            case "a dispute that is not counted":
                integrity["disputes"] = new JsonArray(Dispute(3, "no_majority"));
                break;
            case "a row three machines settled that is not listed":
                rows[2]["settled_by"] = "dispute";
                break;
            case "a row on one machine's word not counted":
                rows[2]["settled_by"] = "one_copy";
                break;
            case "a native row confirmed":
            case "a native row without its sentence":
                rows[0]["axioms"] = new JsonArray("Lean.ofReduceBool");
                break;
            case "a confirmation of one machine without its alarm":
                rows[0]["confirmation"]!["machines"] = 1;
                break;
        }

        var violations = ProofDocumentsValidator.CheckRun([.. rows.Select(Element)], Element(report), Element(integrity), Element(provenance));

        Assert.That(violations.Select(violation => violation.Rule), Does.Contain(rule), string.Join("; ", violations.Select(violation => violation.Detail)));
    }

    #endregion

    #region Replay Tests

    [TestCase("two kernels without nanoda's acceptance", ProofDocumentsValidator.TWO_KERNELS)]
    [TestCase("two kernels without the kernel's verification", ProofDocumentsValidator.TWO_KERNELS)]
    [TestCase("a stages alarm without a disagreement", ProofDocumentsValidator.ALARMS_STAGES)]
    [TestCase("kernels that disagree without the alarm", ProofDocumentsValidator.ALARMS_STAGES)]
    [TestCase("the integrity's kernels flag alone", ProofDocumentsValidator.ALARMS_STAGES)]
    [TestCase("the report's outcome not the certificate's", ProofDocumentsValidator.REPORT_COUNTS)]
    [TestCase("the report's copies not the certificate's", ProofDocumentsValidator.REPORT_COUNTS)]
    [TestCase("the report's messages not the certificate's", ProofDocumentsValidator.REPORT_COUNTS)]
    [TestCase("another profile in the provenance", ProofDocumentsValidator.PROVENANCE)]
    [TestCase("another controller in the provenance", ProofDocumentsValidator.PROVENANCE)]
    [TestCase("the certificate's binding not the integrity's", ProofDocumentsValidator.BINDING)]
    [TestCase("an ending that names a path", ProofDocumentsValidator.MESSAGE_PATH)]
    [TestCase("a certificate that is no object", ProofDocumentsValidator.UNREADABLE)]
    [TestCase("a command that is not its step's line", ProofDocumentsValidator.RECIPE_COMMANDS)]
    [TestCase("a step without its command", ProofDocumentsValidator.RECIPE_COMMANDS)]
    [TestCase("a step whose platform no line can name", ProofDocumentsValidator.RECIPE_COMMANDS)]
    [TestCase("Lean's kernel alone rejecting stated as two kernels", ProofDocumentsValidator.ALARMS_STAGES)]
    public void ABrokenReplayIsFoundByItsRuleTest(string broken, string rule)
    {
        var run = ProofCertificateWriterTests.Replay(ProofReplaySamples.State());
        var certificate = JsonNode.Parse(run.Certificate)!.AsObject();
        var report = JsonNode.Parse(run.Report)!.AsObject();
        var integrity = JsonNode.Parse(run.Integrity)!.AsObject();
        var provenance = JsonNode.Parse(run.Provenance)!.AsObject();
        var verifications = certificate["stages"]!["full"]!["verifications"]!.AsArray();

        switch (broken)
        {
            case "two kernels without nanoda's acceptance":
                certificate["dimensions"]!["kernel_verification"]!["kernels"]![1]!["outcome"] = "undetermined";
                break;
            case "two kernels without the kernel's verification":
                verifications.RemoveAt(1);
                break;
            case "a stages alarm without a disagreement":
                integrity["alarms"] = new JsonArray("stages_disagree");
                break;
            case "kernels that disagree without the alarm":
                verifications[1]!["outcome"] = "kernel_rejected";
                break;
            case "the integrity's kernels flag alone":
                integrity["replay"]!["kernels_disagree"] = true;
                break;
            case "the report's outcome not the certificate's":
                report["replay"]!["outcome"] = "kernel_rejected";
                break;
            case "the report's copies not the certificate's":
                report["replay"]!["stages"]!["full"]!["verifications"]![0]!["copies"]!.AsArray().RemoveAt(0);
                break;
            case "the report's messages not the certificate's":
                report["messages"] = new JsonArray();
                break;
            case "another profile in the provenance":
                provenance["profile"]!["machines_agreed"] = 3;
                break;
            case "another controller in the provenance":
                provenance["controller"] = "0.9.0";
                break;
            case "the certificate's binding not the integrity's":
                certificate["dimensions"]!["execution_integrity"]!["binding"] = "mixed";
                break;
            case "an ending that names a path":
                verifications[0]!["ending"]!["message"] = "could not open C:\\Users\\alice\\export.ndjson";
                break;
            case "a command that is not its step's line":
                certificate["recheck"]!["commands"]![3] = "tar -xf lean-4.36.0-linux.tar.zst";
                break;
            case "a step without its command":
                certificate["recheck"]!["commands"]!.AsArray().RemoveAt(0);
                break;
            case "a step whose platform no line can name":
                certificate["recheck"]!["recipe"]![1]!["platforms"] = new JsonArray("linux-arm64");
                break;
            case "Lean's kernel alone rejecting stated as two kernels":
                verifications[0]!["outcome"] = "kernel_rejected";
                break;
            case "a certificate that is no object":
                var violations = ProofDocumentsValidator.ReplayRun(Element(JsonValue.Create(5)!), Element(report), Element(integrity), Element(provenance));
                Assert.That(violations.Select(violation => violation.Rule), Does.Contain(rule));
                return;
        }

        var found = ProofDocumentsValidator.ReplayRun(Element(certificate), Element(report), Element(integrity), Element(provenance));

        Assert.That(found.Select(violation => violation.Rule), Does.Contain(rule), string.Join("; ", found.Select(violation => violation.Detail)));
    }

    [Test]
    public void ADisputeThatLeftItsRowItsAnswerIsNoViolationTest()
    {
        // Row 3 rests on one machine after three more were short: the row says nothing of it but the integrity document does.
        var rows = ProofDocumentSamples.CheckRows();
        rows[3].State.Recheck = new ProofRowAnswerData { Verdict = ProofResultWords.REJECTED, Execution = ProofResultWords.COMPLETED, Path = ProofResultWords.POOL, Copies = 1 };
        rows[3].State.Dispute = new ProofRowAnswerData { Dispute = ProofRunWords.TOO_FEW_COPIES };
        var ledger = ProofDocumentSamples.CheckLedger();
        ledger.Disputes = [new ProofDisputeData { Index = 3, Cause = ProofRunWords.COPIES_SHORT, Outcome = ProofRunWords.TOO_FEW_COPIES, Copies = 2 }];
        ledger.DisputeCauses = [ProofCountData.Of(ProofRunWords.COPIES_SHORT, 1)];

        var run = ProofDocumentRun.Check(rows, ProofDocumentSamples.CheckProvenance(), ledger, ProofDocumentSamples.CheckOptions(), ProofDocumentSamples.CheckProfile());
        Assert.That(run.Violations().Select(violation => violation.Detail), Is.Empty);
        Assert.That(run.Rows[3].GetProperty("settled_by").GetString(), Is.EqualTo(ProofRunWords.ONE_COPY));
    }

    [TestCase(ProofResultWords.REJECTED, true)]
    [TestCase(ProofResultWords.ACCEPTED, false)]
    [TestCase("", true, TestName = "{m}(a row that stood on nothing could not be chosen, and the sample does not change without it)")]
    public void ARowAskedOfThreeForALieInItsPackageIsSampledByWhatItStoodOnTest(string before, bool holds)
    {
        // Sixty rejections on one machine's word: the sample takes fifty, and one of the ten it left went to three more
        // machines because a re-check found a lie in its package.
        const int ROWS = 60;
        var seed = ProofDocumentSamples.CheckRun().SampleSeed;
        var sampled = ProofSample.Rechecked(seed, [.. Enumerable.Range(0, ROWS)], ProofCheckOptionsRules.DEFAULT_RECHECK_RATE);
        var asked = Enumerable.Range(0, ROWS).First(index => !sampled.Contains(index));
        var rows = Enumerable.Range(0, ROWS).Select(index => new ProofResultsRowData
        {
            Index = index,
            Id = $"item-{index}",
            Sample = sampled.Contains(index) ? ProofSample.RECHECK : "",
            State = new ProofRowStateData
            {
                Status = ProofRunWords.OK,
                First = ProofDocumentSamples.Answer(ProofResultWords.REJECTED, ProofResultWords.FRESH),
                Recheck = sampled.Contains(index) ? ProofDocumentSamples.Answer(ProofResultWords.REJECTED, ProofResultWords.FRESH, 2) : null,
                Dispute = index == asked ? Resolved(ProofDocumentSamples.Answer(ProofResultWords.REJECTED, ProofResultWords.FRESH, 3)) : null,
                Expected = ProofRunWords.NONE,
                Binding = ProofRunWords.BOUND
            },
            Answer = ProofDocumentSamples.Rejected()
        }).ToList();

        var ledger = ProofDocumentSamples.CheckLedger();
        ledger.Disputes = [new ProofDisputeData { Index = asked, Cause = ProofRunWords.LIE_IN_PACKAGE, Outcome = ProofRunWords.RESOLVED, Copies = 4, Before = before }];
        ledger.DisputeCauses = [ProofCountData.Of(ProofRunWords.LIE_IN_PACKAGE, 1)];
        var provenance = ProofDocumentSamples.CheckProvenance();
        provenance.Rows = ROWS;

        var found = ProofDocumentRun.Check(rows, provenance, ledger, ProofDocumentSamples.CheckOptions(), ProofDocumentSamples.CheckProfile()).Violations();
        Assert.That(found.Select(violation => violation.Rule), holds ? Is.Empty : Does.Contain(ProofDocumentsValidator.SAMPLE), string.Join("; ", found.Select(violation => violation.Detail)));
    }

    [Test]
    public void AThousandViolationsAreListedAndNoMoreTest()
    {
        var run = Check();
        var rows = Enumerable.Repeat(run.Rows[2], 3_000);
        Assert.That(ProofDocumentsValidator.CheckRun(rows, ProofDocumentRun.Parse(run.Report), ProofDocumentRun.Parse(run.Integrity), ProofDocumentRun.Parse(run.Provenance)),
            Has.Count.EqualTo(ProofDocumentsValidator.MAX_VIOLATIONS));
    }

    [Test]
    public void DocumentsOfAnyShapeAreReadWithoutAnExceptionTest()
    {
        var shapes = new[] { "null", "5", "\"text\"", "[]", "{}", "{\"messages\": 7, \"stages\": []}", "{\"check\": {\"statuses\": [1]}}" };

        Assert.Multiple(() =>
        {
            foreach (var shape in shapes)
            {
                var element = ProofDocumentRun.Parse(shape);
                Assert.That(() => ProofDocumentsValidator.CheckRun([element, element], element, element, element), Throws.Nothing, shape);
                Assert.That(() => ProofDocumentsValidator.ReplayRun(element, element, element, element), Throws.Nothing, shape);
            }
        });
    }

    [Test]
    public void EveryRuleHasAFixedWordTest()
    {
        Assert.That(ProofDocumentsValidator.RULES, Is.Unique.And.All.Matches<string>(rule => rule.All(character => character is >= 'a' and <= 'z' or '_')));
    }

    #endregion

    #region Tools

    private static ProofDocumentRun.CheckDocuments Check()
    {
        return ProofDocumentRun.Check(ProofDocumentSamples.CheckRows(), ProofDocumentSamples.CheckProvenance(), ProofDocumentSamples.CheckLedger(),
            ProofDocumentSamples.CheckOptions(), ProofDocumentSamples.CheckProfile());
    }

    private static JsonObject Dispute(int index, string outcome)
    {
        return new JsonObject { ["index"] = index, ["cause"] = "outcomes_differ", ["outcome"] = outcome, ["copies"] = 6, ["before"] = "" };
    }

    private static ProofRowAnswerData Resolved(ProofRowAnswerData answer)
    {
        answer.Dispute = ProofRunWords.RESOLVED;
        return answer;
    }

    private static JsonElement Element(JsonNode node)
    {
        return ProofDocumentRun.Parse(node.ToJsonString());
    }

    #endregion
}
