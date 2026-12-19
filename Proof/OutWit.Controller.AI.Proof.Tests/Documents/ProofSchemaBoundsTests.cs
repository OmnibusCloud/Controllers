using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Model.Writing;
using static OutWit.Controller.AI.Proof.Tests.Documents.ProofSchemaWordsTests;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The schemas held to the model's constants: every bound a schema states (a length, a count of
/// items, a greatest number) is the constant the model holds it by, and every schema names its
/// file, its draft of JSON Schema and its document, and is closed.
/// </summary>
[TestFixture]
public sealed class ProofSchemaBoundsTests
{
    #region Sources

    private static IEnumerable<TestCaseData> Files()
    {
        return ProofDocumentRun.OUTPUTS.Values.Concat(ProofDocumentRun.INPUTS).Select(file => new TestCaseData(file).SetName($"{{m}}({file})"));
    }

    #endregion

    #region Bound Tests

    [TestCase("proof-results.schema.json", "properties.message.maxLength", ProofResultWords.MAX_MESSAGE_CHARACTERS)]
    [TestCase("proof-results.schema.json", "properties.tags.maxLength", ProofInputLimits.TAGS_CHARACTERS)]
    [TestCase("proof-results.schema.json", "properties.error.properties.message.maxLength", ProofResultWords.MAX_MESSAGE_CHARACTERS)]
    [TestCase("proof-certificate.schema.json", "properties.claim.properties.theorems.maxItems", ProofExportLimits.THEOREMS)]
    [TestCase("proof-certificate.schema.json", "properties.claim.properties.challenge.properties.modules.maxItems", ProofInputLimits.CHALLENGE_MODULES)]
    [TestCase("proof-certificate.schema.json", "properties.claim.properties.challenge.properties.modules.items.properties.text.maxLength", ProofLangLimits.MODULE_BYTES)]
    [TestCase("proof-certificate.schema.json", "properties.claim.properties.challenge.properties.thread_stack_kb.maximum", ProofInputLimits.THREAD_STACK_KB)]
    [TestCase("proof-certificate.schema.json", "properties.claim.properties.permitted_axioms.maxItems", ProofAxiomPolicyRules.MAX_AXIOMS)]
    [TestCase("proof-certificate.schema.json", "$defs.challenge_options.properties.maxHeartbeats.maximum", ProofInputLimits.CHALLENGE_HEARTBEATS_CEILING)]
    [TestCase("proof-certificate.schema.json", "$defs.verification.properties.ending.properties.message.maxLength", ProofResultWords.MAX_MESSAGE_CHARACTERS)]
    [TestCase("proof-certificate.schema.json", "properties.refusal.properties.message.maxLength", ProofResultWords.MAX_MESSAGE_CHARACTERS)]
    [TestCase("proof-certificate.schema.json", "$defs.statement_check.properties.message.maxLength", ProofResultWords.MAX_MESSAGE_CHARACTERS)]
    [TestCase("proof-provenance.schema.json", "properties.options.anyOf[0].properties.max_heartbeats.maximum", ProofCheckOptionsRules.MAX_HEARTBEATS)]
    [TestCase("proof-provenance.schema.json", "properties.options.anyOf[0].properties.hard_cap_s.maximum", ProofCheckOptionsRules.MAX_HARD_CAP_SECONDS)]
    [TestCase("proof-provenance.schema.json", "properties.options.anyOf[1].properties.memory_cap_mb.maximum", ProofReplayOptionsRules.MAX_MEMORY_CAP_MB)]
    [TestCase("proof-provenance.schema.json", "properties.options.anyOf[1].properties.wall_cap_min.maximum", ProofReplayOptionsRules.MAX_WALL_CAP_MINUTES)]
    [TestCase("proof-provenance.schema.json", "$defs.axioms.maxItems", ProofAxiomPolicyRules.MAX_AXIOMS)]
    [TestCase("proof-report.schema.json", "$defs.check_options.properties.max_heartbeats.maximum", ProofCheckOptionsRules.MAX_HEARTBEATS)]
    [TestCase("proof-report.schema.json", "$defs.check_options.properties.hard_cap_s.maximum", ProofCheckOptionsRules.MAX_HARD_CAP_SECONDS)]
    [TestCase("proof-report.schema.json", "$defs.replay_options.properties.memory_cap_mb.maximum", ProofReplayOptionsRules.MAX_MEMORY_CAP_MB)]
    [TestCase("proof-report.schema.json", "$defs.replay_options.properties.wall_cap_min.maximum", ProofReplayOptionsRules.MAX_WALL_CAP_MINUTES)]
    [TestCase("proof-capabilities.schema.json", "$defs.check_options.properties.max_heartbeats.maximum", ProofCheckOptionsRules.MAX_HEARTBEATS)]
    [TestCase("proof-capabilities.schema.json", "$defs.replay_options.properties.memory_cap_mb.maximum", ProofReplayOptionsRules.MAX_MEMORY_CAP_MB)]
    [TestCase("proof-items.schema.json", "properties.challenge.maxLength", ProofLangLimits.CHALLENGE_BYTES)]
    [TestCase("proof-items.schema.json", "properties.solution.maxLength", ProofLangLimits.SOLUTION_BYTES)]
    [TestCase("proof-items.schema.json", "properties.open.maxItems", ProofInputLimits.OPEN_ENTRIES)]
    [TestCase("proof-items.schema.json", "properties.open.items.maxLength", ProofLangLimits.OPEN_BYTES)]
    [TestCase("proof-items.schema.json", "properties.tags.maxLength", ProofInputLimits.TAGS_CHARACTERS)]
    [TestCase("proof-replay-manifest.schema.json", "properties.theorems.maxItems", ProofExportLimits.THEOREMS)]
    [TestCase("proof-replay-manifest.schema.json", "properties.theorems.items.maxLength", ProofExportLimits.THEOREM_NAME_BYTES)]
    [TestCase("proof-replay-manifest.schema.json", "properties.export.properties.bytes.maximum", ProofExportLimits.EXPORT_BYTES)]
    [TestCase("proof-replay-manifest.schema.json", "properties.compiled.properties.blob_bytes.maximum", ProofInputLimits.COMPILED_BYTES)]
    [TestCase("proof-replay-manifest.schema.json", "properties.compiled.properties.modules.maxItems", ProofInputLimits.COMPILED_MODULES)]
    [TestCase("proof-replay-manifest.schema.json", "properties.compiled.properties.solution_module.maxLength", ProofExportLimits.THEOREM_NAME_BYTES)]
    [TestCase("proof-challenge.schema.json", "properties.modules.maxItems", ProofInputLimits.CHALLENGE_MODULES)]
    [TestCase("proof-challenge.schema.json", "properties.modules.items.properties.text.maxLength", ProofLangLimits.MODULE_BYTES)]
    [TestCase("proof-challenge.schema.json", "properties.theorems.maxItems", ProofExportLimits.THEOREMS)]
    [TestCase("proof-challenge.schema.json", "properties.thread_stack_kb.maximum", ProofInputLimits.THREAD_STACK_KB)]
    [TestCase("proof-challenge.schema.json", "properties.options.properties.maxHeartbeats.maximum", ProofInputLimits.CHALLENGE_HEARTBEATS_CEILING)]
    public void ABoundOfASchemaIsTheModelsConstantTest(string file, string path, long bound)
    {
        Assert.That(At(Schema(file), path).GetInt64(), Is.EqualTo(bound));
    }

    [Test]
    public void AnItemsIdIsBoundedByTheModelsLengthTest()
    {
        Assert.That(At(Schema("proof-items.schema.json"), "properties.id.pattern").GetString(), Is.EqualTo($"^[A-Za-z0-9._-]{{1,{ProofInputLimits.ID_CHARACTERS}}}$"));
    }

    [TestCaseSource(nameof(Files))]
    public void EverySchemaNamesItsFileAndItsDocumentTest(string file)
    {
        var schema = Schema(file);
        var folder = ProofDocumentRun.INPUTS.Contains(file) ? ProofDocumentRun.MODEL_DOCS : ProofDocumentRun.CONTROLLER_DOCS;

        Assert.Multiple(() =>
        {
            Assert.That(schema.GetProperty("$schema").GetString(), Is.EqualTo("https://json-schema.org/draft/2020-12/schema"));
            Assert.That(schema.GetProperty("$id").GetString(), Is.EqualTo($"https://github.com/OmnibusCloud/Controllers/AI/{folder["Proof/".Length..]}/{file}"), "the name it was published under");
            Assert.That(schema.GetProperty("additionalProperties").GetBoolean(), Is.False, "closed");
            var document = ProofDocumentRun.OUTPUTS.FirstOrDefault(output => output.Value == file).Key;
            if (document is not null && document != ProofDocumentWords.RESULTS)
                Assert.That(At(schema, "properties.schema.const").GetString(), Is.EqualTo(document));
        });
    }

    #endregion
}
