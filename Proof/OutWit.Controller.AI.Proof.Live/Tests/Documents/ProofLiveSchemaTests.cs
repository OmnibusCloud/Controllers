using System.Text.Json;
using OutWit.Controller.AI.Proof.Live.Documents;
using OutWit.Controller.AI.Proof.Live.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Live.Tests.Documents;

[TestFixture]
public sealed class ProofLiveSchemaTests
{
    #region Load Tests

    [Test]
    public void EverySchemaOfTheControllerIsBesideTheToolAndLoadsTest()
    {
        var schemas = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, ProofLiveDocuments.DOCS_FOLDER), "proof-*.schema.json");

        Assert.That(schemas.Select(Path.GetFileName), Is.SupersetOf(ProofLiveDocuments.RUN.Concat(ProofLiveDocuments.REPLAY).Append(ProofLiveDocuments.CAPABILITIES).Select(document => document.Schema).Distinct()));
        foreach (var schema in schemas)
            Assert.That(() => ProofLiveSchema.Load(schema), Throws.Nothing, Path.GetFileName(schema));
    }

    [TestCase("{\"format\":\"date\"}", "format")]
    [TestCase("{\"$ref\":\"https://example.org/other.json\"}", "refers to")]
    [TestCase("{\"$ref\":\"#/$defs/missing\",\"$defs\":{}}", "refers to")]
    [TestCase("{\"type\":\"decimal\"}", "decimal")]
    [TestCase("{\"$defs\":{\"x\":{\"patternProperties\":{}}}}", "patternProperties")]
    public void ASchemaThatUsesWhatTheToolDoesNotCheckIsRefusedWhenItIsLoadedTest(string json, string named)
    {
        Assert.That(() => ProofLiveSchema.Parse("s", json), Throws.TypeOf<InvalidDataException>().With.Message.Contains(named));
    }

    #endregion

    #region Check Tests

    [Test]
    public void TheDocumentsOfRealRunsHoldToTheirSchemasTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var (folder, documents) in new[] { (ProofLiveFixtures.CHECK, ProofLiveDocuments.RUN), (ProofLiveFixtures.REPLAY, ProofLiveDocuments.REPLAY) })
            {
                foreach (var document in documents)
                {
                    var verdict = ProofLiveDocumentCheck.CheckFile(Path.Combine(folder, document.File), ProofLiveDocuments.SchemaOf(document), document.Lines);
                    Assert.That(verdict.Errors, Is.Empty, document.File);
                    Assert.That(verdict.IsValid, Is.True, document.File);
                }
            }
        });
    }

    [Test]
    public void TheExamplesOfTheControllerHoldToTheirSchemasTest()
    {
        var results = ProofLiveDocumentCheck.CheckFile(Path.Combine(ProofLiveFixtures.EXAMPLES, "results.jsonl"), ProofLiveDocuments.SchemaOf(ProofLiveDocuments.RESULTS), true);
        var report = ProofLiveDocumentCheck.CheckFile(Path.Combine(ProofLiveFixtures.EXAMPLES, "report-check.json"), ProofLiveDocuments.SchemaOf(ProofLiveDocuments.REPORT), false);
        var certificate = ProofLiveDocumentCheck.CheckFile(Path.Combine(ProofLiveFixtures.EXAMPLES, "certificate-pfr.json"), ProofLiveDocuments.SchemaOf(ProofLiveDocuments.CERTIFICATE), false);

        Assert.Multiple(() =>
        {
            Assert.That(results.Errors, Is.Empty);
            Assert.That(results.Items, Is.EqualTo(5));
            Assert.That(report.Errors, Is.Empty);
            Assert.That(certificate.Errors, Is.Empty);
        });
    }

    [TestCase("\"verdict\":\"accepted\"", "\"verdict\":\"proved\"", "line 2: $.verdict: is \"proved\", none of")]
    [TestCase("\"counted\":\"verified\"", "\"counted\":7", "line 2: $.counted: is a number")]
    [TestCase("\"tags\":\"\"}", "\"tags\":\"\",\"node\":\"x\"}", "line 1: $: has 'node', which is no field of it")]
    [TestCase("\"export_sha256\":\"25172d6e", "\"export_sha256\":\"XX172d6e", "line 2: $.export_sha256: is ")]
    public void ARowOfAnotherShapeIsSaidWithItsLineAndItsPathTest(string honest, string broken, string said)
    {
        var folder = ProofLiveFixtures.Folder();
        try
        {
            var copy = ProofLiveFixtures.Copy(ProofLiveFixtures.CHECK, folder);
            var results = Path.Combine(copy, ProofLiveDocuments.RESULTS.File);
            ProofLiveFixtures.Replace(results, honest, broken);

            var verdict = ProofLiveDocumentCheck.CheckFile(results, ProofLiveDocuments.SchemaOf(ProofLiveDocuments.RESULTS), true);

            Assert.That(verdict.IsValid, Is.False);
            Assert.That(verdict.Faulty, Is.EqualTo(1));
            Assert.That(verdict.Errors, Has.Some.StartsWith(said));
        }
        finally
        {
            ProofLiveFixtures.Remove(folder);
        }
    }

    [TestCase("{\"anyOf\":[{\"type\":\"string\"},{\"type\":\"integer\"}]}", "1.5", "holds to none of the 2 shapes")]
    [TestCase("{\"oneOf\":[{\"type\":\"number\"},{\"type\":\"integer\"}]}", "2", "holds to 2 of the 2 shapes")]
    [TestCase("{\"not\":{\"const\":0}}", "0", "has a shape it may not have")]
    [TestCase("{\"maxProperties\":1}", "{\"a\":1,\"b\":2}", "has 2 members, more than 1")]
    [TestCase("{\"$defs\":{\"d\":{\"type\":\"string\",\"pattern\":\"^[a-f0-9]{4}$\"}},\"$ref\":\"#/$defs/d\"}", "\"abcd\\n\"", "does not match")]
    [TestCase("{\"if\":{\"properties\":{\"k\":{\"const\":\"a\"}}},\"then\":{\"required\":[\"x\"]},\"else\":{\"required\":[\"y\"]}}", "{\"k\":\"b\"}", "lacks 'y'")]
    public void EveryKeywordTheSchemasUseRefusesWhatItShouldTest(string schema, string value, string said)
    {
        using var document = JsonDocument.Parse(value);

        Assert.That(ProofLiveSchema.Parse("s", schema).Check(document.RootElement, 5), Has.Some.Contains(said));
    }

    [TestCase("{\"anyOf\":[{\"type\":\"string\"},{\"type\":\"integer\"}]}", "2")]
    [TestCase("{\"oneOf\":[{\"type\":\"string\"},{\"type\":\"integer\"}]}", "2")]
    [TestCase("{\"not\":{\"const\":0}}", "1")]
    [TestCase("{\"maxProperties\":2}", "{\"a\":1,\"b\":2}")]
    [TestCase("{\"$defs\":{\"d\":{\"type\":\"string\",\"pattern\":\"^[a-f0-9]{4}$\"}},\"$ref\":\"#/$defs/d\"}", "\"abcd\"")]
    [TestCase("{\"if\":{\"properties\":{\"k\":{\"const\":\"a\"}}},\"then\":{\"required\":[\"x\"]},\"else\":{\"required\":[\"y\"]}}", "{\"k\":\"a\",\"x\":1}")]
    public void EveryKeywordTheSchemasUseTakesWhatItShouldTest(string schema, string value)
    {
        using var document = JsonDocument.Parse(value);

        Assert.That(ProofLiveSchema.Parse("s", schema).Check(document.RootElement, 5), Is.Empty);
    }

    [Test]
    public void AChainOfReferencesThatNeverReachesAValueIsCutTest()
    {
        var schema = ProofLiveSchema.Parse("s", "{\"$defs\":{\"a\":{\"$ref\":\"#/$defs/b\"},\"b\":{\"$ref\":\"#/$defs/a\"}},\"$ref\":\"#/$defs/a\"}");
        using var document = JsonDocument.Parse("1");

        Assert.That(schema.Check(document.RootElement, 5), Has.Some.Contains("deeper than the check goes"));
    }

    #endregion
}
