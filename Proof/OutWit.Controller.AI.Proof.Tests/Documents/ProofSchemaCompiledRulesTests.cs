using System.Text.Json.Nodes;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The schemas' rules of the compiled form, each with a document broken on its purpose: the manifest's
/// <c>solution_module</c>, the certificate's <c>statement_integrity.checked_by</c> and its
/// <c>inputs.export.statement_check</c>. An honest document passes, and the same document with one rule
/// broken does not.
/// </summary>
[TestFixture]
public sealed class ProofSchemaCompiledRulesTests
{
    #region Constants

    private const string MANIFEST = """
        {"schema": "proof-replay-manifest/1", "form": "compiled", "lean": "4.36.0-rc1", "lean_githash": "c9afcddf514a6772bd4d649f7cfc04eff0b9f15e",
         "mathlib": "d88814353fcbcc0461c55b2a4585d3f44d903df1", "project": {"name": "Pro", "url": "https://github.com/example/pro", "commit": "f7487cc9da4d1e73f009dc0280cd5b958f3e2c78"},
         "theorems": ["Pro.main"], "export": null,
         "compiled": {"blob_sha256": "DIGEST", "blob_bytes": 177000000, "archive": "zip", "solution_module": "Solution",
                      "modules": [{"module": "Solution", "olean": "DIGEST", "olean_server": null, "olean_private": null, "ir": null},
                                  {"module": "Pro.Defs", "olean": "DIGEST", "olean_server": null, "olean_private": null, "ir": null}]},
         "sources": null}
        """;

    #endregion

    #region Manifest Tests

    [TestCase("honest", true)]
    [TestCase("the compiled form without its solution module", false)]
    [TestCase("an empty solution module", false)]
    [TestCase("a solution module of another type", false)]
    public void ACompiledManifestIsTakenExactlyWhenItsRulesHoldTest(string broken, bool valid)
    {
        var manifest = Node(MANIFEST.Replace("DIGEST", ProofDocumentSamples.Digest("x"), StringComparison.Ordinal));
        var compiled = manifest["compiled"]!.AsObject();
        switch (broken)
        {
            case "the compiled form without its solution module":
                compiled.Remove("solution_module");
                break;
            case "an empty solution module":
                compiled["solution_module"] = "";
                break;
            case "a solution module of another type":
                compiled["solution_module"] = new JsonArray("Solution");
                break;
        }

        Assert.That(ProofDocumentRun.InputSchema("proof-replay-manifest.schema.json").IsValid(ProofDocumentRun.Parse(manifest.ToJsonString())), Is.EqualTo(valid));
    }

    #endregion

    #region Certificate Tests

    [TestCase("honest", true)]
    [TestCase("checked by the comparator though not checked", false)]
    [TestCase("checked by nobody though matched", false)]
    [TestCase("checked by a word outside its list", false)]
    [TestCase("a statement check in the export form", false)]
    [TestCase("the compiled form with a passed check", true)]
    [TestCase("the compiled form with a refusal", true)]
    [TestCase("the compiled form with a check that did not settle", true)]
    [TestCase("the compiled form without its statement check", false)]
    [TestCase("a passed check with a message", false)]
    [TestCase("a passed check without its axioms", false)]
    [TestCase("a check that did not settle with axioms", false)]
    [TestCase("a check that ran a kernel", false)]
    [TestCase("a check of another function", false)]
    [TestCase("a check outcome outside its list", false)]
    public void ACertificatesStatementCheckIsTakenExactlyWhenItsRulesHoldTest(string broken, bool valid)
    {
        var certificate = Node(ProofCertificateWriterTests.Replay(ProofReplaySamples.State()).Certificate);
        var statement = certificate["dimensions"]!["statement_integrity"]!;
        var export = certificate["inputs"]!["export"]!;
        switch (broken)
        {
            case "checked by the comparator though not checked":
                statement["result"] = ProofRunWords.NOT_CHECKED;
                break;
            case "checked by nobody though matched":
                statement["checked_by"] = null;
                break;
            case "checked by a word outside its list":
                statement["checked_by"] = ProofResultWords.KERNEL;
                break;
            case "a statement check in the export form":
                export["statement_check"] = Check(ProofRunWords.PASSED);
                break;
            case "the compiled form with a passed check":
                Compiled(certificate, Check(ProofRunWords.PASSED));
                break;
            case "the compiled form with a refusal":
                Compiled(certificate, Check(ProofResultWords.STATEMENT_MISMATCH));
                break;
            case "the compiled form with a check that did not settle":
                Compiled(certificate, Check(null));
                break;
            case "the compiled form without its statement check":
                Compiled(certificate, Check(ProofRunWords.PASSED));
                export.AsObject().Remove("statement_check");
                break;
            case "a passed check with a message":
                Compiled(certificate, Check(ProofRunWords.PASSED))["message"] = "error: Illegal axiom detected: 'sorryAx'";
                break;
            case "a passed check without its axioms":
                Compiled(certificate, Check(ProofRunWords.PASSED))["axioms_used"] = null;
                break;
            case "a check that did not settle with axioms":
                Compiled(certificate, Check(null))["axioms_used"] = new JsonArray("propext");
                break;
            case "a check that ran a kernel":
                Compiled(certificate, Check(ProofRunWords.PASSED))["kernel"] = ProofDocumentWords.KERNEL_LEAN;
                break;
            case "a check of another function":
                Compiled(certificate, Check(ProofRunWords.PASSED))["function"] = "Lake.Check.verifyMatch";
                break;
            case "a check outcome outside its list":
                Compiled(certificate, Check(ProofResultWords.KERNEL_REJECTED));
                break;
        }

        Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.CERTIFICATE).IsValid(ProofDocumentRun.Parse(certificate.ToJsonString())), Is.EqualTo(valid));
    }

    #endregion

    #region Tools

    /// <summary>The certificate made the compiled form's, with the given check on its export; gives the check.</summary>
    private static JsonObject Compiled(JsonObject certificate, JsonObject check)
    {
        certificate["inputs"]!["form"] = ProofRunWords.COMPILED;
        certificate["inputs"]!["compiled"] = JsonNode.Parse($$"""{"blob_sha256": "{{ProofDocumentSamples.Digest("z")}}", "blob_bytes": 177000000, "modules": 79}""");
        certificate["inputs"]!["export"]!["statement_check"] = check;
        return check;
    }

    /// <summary>A settled statement check of an outcome: a refusal's message, a pass's axioms, nothing of either when it did not settle.</summary>
    private static JsonObject Check(string? outcome)
    {
        return new JsonObject
        {
            ["outcome"] = outcome,
            ["message"] = outcome is null or ProofRunWords.PASSED ? null : "error: Challenge and solution theorem statement do not match: 'Marton.pfr_conjecture'",
            ["function"] = ProofDocumentWords.CHECK_FUNCTION,
            ["version"] = "4.36.0",
            ["kernel"] = ProofRunWords.NOT_RUN,
            ["axioms_used"] = outcome == ProofRunWords.PASSED ? new JsonArray("Classical.choice", "Quot.sound", "propext") : null,
            ["copies_asked"] = 2,
            ["copies_completed"] = outcome is null ? 0 : 2,
            ["machines_agreed"] = outcome is null ? 0 : 2,
            ["settled_by"] = outcome is null ? "" : ProofRunWords.COPIES,
            ["seconds"] = outcome is null ? null : 15.6,
            ["peak_bytes"] = outcome is null ? null : 891289600
        };
    }

    private static JsonObject Node(string json)
    {
        return JsonNode.Parse(json)!.AsObject();
    }

    #endregion
}
