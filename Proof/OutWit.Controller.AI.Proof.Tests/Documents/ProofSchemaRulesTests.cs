using System.Text.Json.Nodes;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The schemas' own rules, each with a document broken on its purpose: an honest document the
/// writers wrote passes, and the same document with one rule broken (a member the schema does not
/// list, a word outside its list, a member that depends on another set otherwise) does not. What a
/// lab writes is held the same way, from the examples' item, the PFR kit's manifest and a challenge.
/// </summary>
[TestFixture]
public sealed class ProofSchemaRulesTests
{
    #region Constants

    private const string MANIFEST = """
        {"schema": "proof-replay-manifest/1", "form": "export", "lean": "4.36.0", "lean_githash": "611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9",
         "mathlib": "fc4f59e577feb1a4956671bc04ac18aaaf8cd842", "project": {"name": "PFR", "url": "https://github.com/teorth/pfr", "commit": "54dc86a9c2eb28daf5b9f7593205cdc12345f27c"},
         "theorems": ["Marton.pfr_conjecture"],
         "export": {"blob_sha256": "DIGEST", "blob_bytes": 80948380, "compression": "zstd", "sha256": "DIGEST", "bytes": 472539390, "command": "lake env leanexport PFRPalomar.Solution -- Marton.pfr_conjecture"},
         "sources": null}
        """;

    private const string CHALLENGE = """
        {"schema": "proof-challenge/1", "source": "catalogue", "catalogue": {"id": "mathlib/RiemannHypothesis", "revision": "fc4f59e577feb1a4956671bc04ac18aaaf8cd842", "sha256": "DIGEST"},
         "modules": [{"name": "Statements", "text": "import Mathlib"}, {"name": "Challenge", "text": "import Statements"}], "theorems": ["riemannHypothesis"],
         "options": {"autoImplicit": false, "maxHeartbeats": 4000000}, "thread_stack_kb": 400000}
        """;

    #endregion

    #region Results Tests

    [TestCase("honest", true)]
    [TestCase("a member the schema does not list", false)]
    [TestCase("a status outside its list", false)]
    [TestCase("an ok row with a code", false)]
    [TestCase("an accepted row counted none", false)]
    [TestCase("a confirmed acceptance counted unverified", false)]
    [TestCase("a refused confirmation counted verified", false)]
    [TestCase("a refused confirmation without its code", false)]
    [TestCase("a row that is not accepted with an export", false)]
    [TestCase("a row without a path with heartbeats", false)]
    [TestCase("a short digest", false)]
    public void AResultsRowIsTakenExactlyWhenItsRulesHoldTest(string broken, bool valid)
    {
        var row = Node(Check().Results[0]);
        switch (broken)
        {
            case "a member the schema does not list":
                row["machine"] = "a";
                break;
            case "a status outside its list":
                row["status"] = "skipped";
                break;
            case "an ok row with a code":
                row["code"] = "no_answer";
                break;
            case "an accepted row counted none":
                row["counted"] = "none";
                break;
            case "a confirmed acceptance counted unverified":
                row["counted"] = "unverified";
                break;
            case "a refused confirmation counted verified":
                row["confirmation"]!["result"] = "refused";
                row["confirmation"]!["code"] = "kernel_rejected";
                break;
            case "a refused confirmation without its code":
                row["confirmation"]!["result"] = "refused";
                row["counted"] = "unverified";
                break;
            case "a row that is not accepted with an export":
                row["verdict"] = "rejected";
                row["confirmation"]!["result"] = "none";
                row["counted"] = "none";
                break;
            case "a row without a path with heartbeats":
                row["path"] = "none";
                break;
            case "a short digest":
                row["export_sha256"] = "5c1e90ab";
                break;
        }

        Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.RESULTS).IsValid(ProofDocumentRun.Parse(row.ToJsonString())), Is.EqualTo(valid));
    }

    [TestCase("honest", true)]
    [TestCase("a refused row with a verdict", false)]
    [TestCase("a refused row without its sentence", false)]
    [TestCase("a refused row of a code outside the sanitizer's", false)]
    [TestCase("a refused row re-checked", false)]
    public void ARefusedRowIsTakenExactlyWhenItsRulesHoldTest(string broken, bool valid)
    {
        var row = Node(Check().Results[1]);
        switch (broken)
        {
            case "a refused row with a verdict":
                row["verdict"] = "rejected";
                break;
            case "a refused row without its sentence":
                row["message"] = "";
                break;
            case "a refused row of a code outside the sanitizer's":
                row["code"] = "no_answer";
                break;
            case "a refused row re-checked":
                row["recheck"] = JsonNode.Parse("""{"result": "agree", "verdict": "rejected", "copies": 2, "machines": 2}""");
                break;
        }

        Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.RESULTS).IsValid(ProofDocumentRun.Parse(row.ToJsonString())), Is.EqualTo(valid));
    }

    #endregion

    #region Certificate Tests

    [TestCase("honest", true)]
    [TestCase("a member the schema does not list", false)]
    [TestCase("a refusal beside an acceptance", false)]
    [TestCase("a partial assurance without a reason", false)]
    [TestCase("a complete assurance with a reason", false)]
    [TestCase("a disputed assurance beside an acceptance", false)]
    [TestCase("a stage not run with an outcome", false)]
    [TestCase("the export form with compiled files", false)]
    [TestCase("a verification that timed out with an acceptance", false)]
    [TestCase("a catalogue source without its entry", false)]
    [TestCase("a skipped rule without its reason", false)]
    [TestCase("a verified flag that is false", false)]
    [TestCase("a sentence the controller does not write", false)]
    [TestCase("commands without a recipe", false)]
    [TestCase("a challenge option outside the allow-list", false)]
    public void ACertificateIsTakenExactlyWhenItsRulesHoldTest(string broken, bool valid)
    {
        var certificate = Node(ProofCertificateWriterTests.Replay(ProofReplaySamples.State()).Certificate);
        var full = certificate["stages"]!["full"]!;
        switch (broken)
        {
            case "a member the schema does not list":
                certificate["platform"] = "linux-x64";
                break;
            case "a refusal beside an acceptance":
                certificate["refusal"] = JsonNode.Parse("""{"code": "json_invalid", "where": "precheck", "message": ""}""");
                break;
            case "a partial assurance without a reason":
                certificate["assurance"] = "partial";
                break;
            case "a complete assurance with a reason":
                certificate["assurance_reasons"] = new JsonArray("one_kernel");
                break;
            case "a disputed assurance beside an acceptance":
                certificate["assurance"] = "disputed";
                break;
            case "a stage not run with an outcome":
                certificate["stages"]!["fast"] = JsonNode.Parse("""{"state": "not_run", "outcome": "accepted"}""");
                break;
            case "the export form with compiled files":
                certificate["inputs"]!["compiled"] = JsonNode.Parse($$"""{"blob_sha256": "{{ProofDocumentSamples.Digest("x")}}", "blob_bytes": 1, "modules": 1}""");
                break;
            case "a verification that timed out with an acceptance":
                full["verifications"]![1]!["execution"] = "timeout";
                break;
            case "a catalogue source without its entry":
                certificate["claim"]!["challenge"]!["source"] = "catalogue";
                break;
            case "a skipped rule without its reason":
                certificate["inputs"]!["export"]!["precheck"]!["duplicates_checked"] = false;
                break;
            case "a verified flag that is false":
                certificate["inputs"]!["export"]!["verified"] = false;
                break;
            case "a sentence the controller does not write":
                certificate["messages"]!.AsArray().Add("This proof is certainly right.");
                break;
            case "commands without a recipe":
                certificate["recheck"]!["recipe"] = null;
                break;
            case "a challenge option outside the allow-list":
                certificate["claim"]!["challenge"]!["options"] = JsonNode.Parse("""{"debug.skipKernelTC": true}""");
                break;
        }

        Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.CERTIFICATE).IsValid(ProofDocumentRun.Parse(certificate.ToJsonString())), Is.EqualTo(valid));
    }

    #endregion

    #region Run Documents Tests

    [TestCase("honest", true)]
    [TestCase("a check report with a replay part", false)]
    [TestCase("a count by word with a word of its own", false)]
    [TestCase("a count by word without one of its words", false)]
    [TestCase("options of neither mode", false)]
    public void AReportIsTakenExactlyWhenItsRulesHoldTest(string broken, bool valid)
    {
        var report = Node(Check().Report);
        switch (broken)
        {
            case "a check report with a replay part":
                report["replay"] = Node(ProofCertificateWriterTests.Replay(ProofReplaySamples.State()).Report)["replay"]!.DeepClone();
                break;
            case "a count by word with a word of its own":
                report["check"]!["statuses"]!["skipped"] = 0;
                break;
            case "a count by word without one of its words":
                report["check"]!["statuses"]!.AsObject().Remove("disputed");
                break;
            case "options of neither mode":
                report["run"]!["options"]!["stages"] = "full";
                break;
        }

        Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.REPORT).IsValid(ProofDocumentRun.Parse(report.ToJsonString())), Is.EqualTo(valid));
    }

    [TestCase("honest", true)]
    [TestCase("lies of both modes", false)]
    [TestCase("lies of the other mode", false)]
    [TestCase("a dispute by index and by verification", false)]
    [TestCase("an alarm outside its list", false)]
    public void AnIntegrityDocumentIsTakenExactlyWhenItsRulesHoldTest(string broken, bool valid)
    {
        var integrity = Node(Check().Integrity);
        switch (broken)
        {
            case "lies of both modes":
                integrity["summary"]!["verifications_with_lies"] = 0;
                break;
            case "lies of the other mode":
                integrity["summary"]!.AsObject().Remove("items_with_lies");
                integrity["summary"]!["verifications_with_lies"] = 0;
                break;
            case "a dispute by index and by verification":
                integrity["disputes"] = JsonNode.Parse("""[{"index": 2, "verification": "recheck", "cause": "outcomes_differ", "outcome": "resolved", "copies": 5}]""");
                break;
            case "an alarm outside its list":
                integrity["alarms"] = new JsonArray("suspicious");
                break;
        }

        Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.INTEGRITY).IsValid(ProofDocumentRun.Parse(integrity.ToJsonString())), Is.EqualTo(valid));
    }

    [TestCase("honest", true)]
    [TestCase("a check run's inputs with a replay's profile", false)]
    [TestCase("a check run's inputs with a replay's options", false)]
    public void AProvenanceIsTakenExactlyWhenItsRulesHoldTest(string broken, bool valid)
    {
        var provenance = Node(Check().Provenance);
        switch (broken)
        {
            case "a check run's inputs with a replay's profile":
                provenance["profile"] = JsonNode.Parse($$"""{"id": "p", "manifest_sha256": "{{ProofDocumentSamples.Digest("m")}}", "machines_agreed": 2}""");
                break;
            case "a check run's inputs with a replay's options":
                provenance["options"] = JsonNode.Parse("""{"stages": "full", "permitted_axioms": [], "allow_native": false, "memory_cap_mb": 0, "wall_cap_min": 0}""");
                break;
        }

        Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.PROVENANCE).IsValid(ProofDocumentRun.Parse(provenance.ToJsonString())), Is.EqualTo(valid));
    }

    #endregion

    #region Input Tests

    [TestCase("honest", true)]
    [TestCase("a field an item does not have", false)]
    [TestCase("an id with a blank", false)]
    [TestCase("a label outside its words", false)]
    [TestCase("too many open entries", false)]
    public void AnItemIsTakenExactlyWhenItsRulesHoldTest(string broken, bool valid)
    {
        var item = Node(ProofDocumentSamples.ItemLines()[0]);
        switch (broken)
        {
            case "a field an item does not have":
                item["challenge_file"] = "Challenge.lean";
                break;
            case "an id with a blank":
                item["id"] = "numina 04217";
                break;
            case "a label outside its words":
                item["expected"] = "maybe";
                break;
            case "too many open entries":
                item["open"] = new JsonArray([.. Enumerable.Range(0, 17).Select(index => (JsonNode?)JsonValue.Create($"N{index}"))]);
                break;
        }

        Assert.That(ProofDocumentRun.InputSchema("proof-items.schema.json").IsValid(ProofDocumentRun.Parse(item.ToJsonString())), Is.EqualTo(valid));
    }

    [TestCase("honest", true)]
    [TestCase("the export form without its export", false)]
    [TestCase("the export form with compiled files", false)]
    [TestCase("a Lean before 4.35.0", false)]
    [TestCase("a release candidate of 4.35.0", true)]
    [TestCase("the axiom policy in the manifest", false)]
    [TestCase("a theorem named twice", false)]
    public void AManifestIsTakenExactlyWhenItsRulesHoldTest(string broken, bool valid)
    {
        var manifest = Node(MANIFEST.Replace("DIGEST", ProofDocumentSamples.Digest("x"), StringComparison.Ordinal));
        switch (broken)
        {
            case "the export form without its export":
                manifest.AsObject().Remove("export");
                break;
            case "the export form with compiled files":
                manifest["compiled"] = JsonNode.Parse($$"""{"blob_sha256": "{{ProofDocumentSamples.Digest("x")}}", "blob_bytes": 1, "archive": "zip", "modules": [{"module": "PFR", "olean": null, "olean_server": null, "olean_private": null, "ir": null}]}""");
                break;
            case "a Lean before 4.35.0":
                manifest["lean"] = "4.34.0";
                break;
            case "a release candidate of 4.35.0":
                manifest["lean"] = "4.35.0-rc2";
                break;
            case "the axiom policy in the manifest":
                manifest["permitted_axioms"] = new JsonArray("propext");
                break;
            case "a theorem named twice":
                manifest["theorems"] = new JsonArray("Marton.pfr_conjecture", "Marton.pfr_conjecture");
                break;
        }

        Assert.That(ProofDocumentRun.InputSchema("proof-replay-manifest.schema.json").IsValid(ProofDocumentRun.Parse(manifest.ToJsonString())), Is.EqualTo(valid));
    }

    [TestCase("honest", true)]
    [TestCase("a catalogue source without its entry", false)]
    [TestCase("an entry of another source", false)]
    [TestCase("an option outside the allow-list", false)]
    [TestCase("a budget past its ceiling", false)]
    [TestCase("seventeen modules", false)]
    public void AChallengeIsTakenExactlyWhenItsRulesHoldTest(string broken, bool valid)
    {
        var challenge = Node(CHALLENGE.Replace("DIGEST", ProofDocumentSamples.Digest("x"), StringComparison.Ordinal));
        switch (broken)
        {
            case "a catalogue source without its entry":
                challenge.AsObject().Remove("catalogue");
                break;
            case "an entry of another source":
                challenge["source"] = "job_owner";
                break;
            case "an option outside the allow-list":
                challenge["options"]!["pp.all"] = true;
                break;
            case "a budget past its ceiling":
                challenge["options"]!["maxHeartbeats"] = 10_000_001;
                break;
            case "seventeen modules":
                challenge["modules"] = new JsonArray([.. Enumerable.Range(0, 17).Select(index => JsonNode.Parse($$"""{"name": "M{{index}}", "text": ""}"""))]);
                break;
        }

        Assert.That(ProofDocumentRun.InputSchema("proof-challenge.schema.json").IsValid(ProofDocumentRun.Parse(challenge.ToJsonString())), Is.EqualTo(valid));
    }

    #endregion

    #region Tools

    private static ProofDocumentRun.CheckDocuments Check()
    {
        return ProofDocumentRun.Check(ProofDocumentSamples.CheckRows(), ProofDocumentSamples.CheckProvenance(), ProofDocumentSamples.CheckLedger(),
            ProofDocumentSamples.CheckOptions(), ProofDocumentSamples.CheckProfile());
    }

    private static JsonObject Node(string json)
    {
        return JsonNode.Parse(json)!.AsObject();
    }

    #endregion
}
