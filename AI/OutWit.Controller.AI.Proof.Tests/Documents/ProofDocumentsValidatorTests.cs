using System.Text.Json;
using System.Text.Json.Nodes;
using OutWit.Controller.AI.Proof.Model;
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
            case "a certificate that is no object":
                var violations = ProofDocumentsValidator.ReplayRun(Element(JsonValue.Create(5)!), Element(report), Element(integrity), Element(provenance));
                Assert.That(violations.Select(violation => violation.Rule), Does.Contain(rule));
                return;
        }

        var found = ProofDocumentsValidator.ReplayRun(Element(certificate), Element(report), Element(integrity), Element(provenance));

        Assert.That(found.Select(violation => violation.Rule), Does.Contain(rule), string.Join("; ", found.Select(violation => violation.Detail)));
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

    private static JsonElement Element(JsonNode node)
    {
        return ProofDocumentRun.Parse(node.ToJsonString());
    }

    #endregion
}
