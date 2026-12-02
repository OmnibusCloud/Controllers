using System.Reflection;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The schemas held to the model, word for word and number for number, so that nothing a schema
/// lists is typed a second time without a check: each member's list of words is the model's list in
/// its order; every list of a conditional is a part of one of the model's lists in that list's
/// order; every count by word names exactly a list of the model; every fixed value is a word, a
/// document's name or a fixed sentence of the model; every bound a schema states is the model's
/// constant.
/// </summary>
[TestFixture]
public sealed class ProofSchemaWordsTests
{
    #region Constants

    private static readonly Type[] WORD_CLASSES = [typeof(ProofResultWords), typeof(ProofRunWords), typeof(ProofRunRefusals), typeof(ProofDocumentWords), typeof(ProofCapabilitiesWriter), typeof(ProofInputLimits)];

    /// <summary>A member's list of words, by its schema and its path, and the model's list it is.</summary>
    private static readonly (string File, string Path, IReadOnlyList<string> Words, bool Empty)[] LISTS =
    [
        ("proof-results.schema.json", "properties.status", ProofRunWords.STATUSES, false),
        ("proof-results.schema.json", "properties.verdict", ProofResultWords.VERDICTS, false),
        ("proof-results.schema.json", "properties.execution", ProofResultWords.ROW_EXECUTIONS, false),
        ("proof-results.schema.json", "properties.field", [ProofDocumentWords.FIELD_CHALLENGE, ProofDocumentWords.FIELD_SOLUTION], true),
        ("proof-results.schema.json", "properties.error_kind", ProofResultWords.ERROR_KINDS, true),
        ("proof-results.schema.json", "properties.path", ProofResultWords.PATHS, false),
        ("proof-results.schema.json", "properties.confirmation.properties.result", ProofRunWords.CONFIRMATIONS, false),
        ("proof-results.schema.json", "properties.confirmation.properties.scope", ProofRunWords.CONFIRMATION_SCOPES, false),
        ("proof-results.schema.json", "properties.confirmation.properties.code", ProofRunWords.CONFIRMATION_CODES, true),
        ("proof-results.schema.json", "properties.confirmation.properties.settled_by", ProofRunWords.SETTLED_BY, true),
        ("proof-results.schema.json", "properties.counted", ProofRunWords.COUNTED, false),
        ("proof-results.schema.json", "properties.recheck.properties.result", ProofRunWords.RECHECKS, false),
        ("proof-results.schema.json", "properties.recheck.properties.verdict", ProofResultWords.VERDICTS, false),
        ("proof-results.schema.json", "properties.settled_by", ProofRunWords.SETTLED_BY, true),
        ("proof-results.schema.json", "properties.assurance", ProofRunWords.ASSURANCES, false),
        ("proof-results.schema.json", "properties.expected", ProofRunWords.EXPECTED, false),
        ("proof-results.schema.json", "properties.expected_agreement", ProofRunWords.EXPECTED_AGREEMENTS, false),
        ("proof-results.schema.json", "allOf[1].then.properties.code", ProofRunRefusals.SANITIZER_CODES, false),
        ("proof-results.schema.json", "allOf[2].then.properties.code", ProofRunRefusals.NO_RESULT_CODES, false),
        ("proof-results.schema.json", "allOf[3].then.properties.code", ProofRunWords.DISPUTES_STANDING, false),
        ("proof-certificate.schema.json", "properties.assurance", ProofRunWords.ASSURANCES, false),
        ("proof-certificate.schema.json", "properties.assurance_reasons.items", ProofRunWords.ASSURANCE_REASONS, false),
        ("proof-certificate.schema.json", "properties.refusal.properties.code", [.. ProofRunRefusals.PRECHECK_CODES, .. ProofRunRefusals.CERTIFICATE_CODES], false),
        ("proof-certificate.schema.json", "properties.refusal.properties.where", ProofRunRefusals.PLACES, false),
        ("proof-certificate.schema.json", "properties.claim.properties.challenge.properties.source", ProofRunWords.CHALLENGE_SOURCES, false),
        ("proof-certificate.schema.json", "properties.dimensions.properties.statement_integrity.properties.result", ProofRunWords.STATEMENT_INTEGRITIES, false),
        ("proof-certificate.schema.json", "properties.dimensions.properties.axiom_integrity.properties.result", ProofRunWords.AXIOM_INTEGRITIES, false),
        ("proof-certificate.schema.json", "properties.dimensions.properties.kernel_verification.properties.result", ProofRunWords.KERNEL_VERIFICATIONS, false),
        ("proof-certificate.schema.json", "properties.dimensions.properties.kernel_verification.properties.scope", ProofRunWords.KERNEL_SCOPES, false),
        ("proof-certificate.schema.json", "properties.dimensions.properties.kernel_verification.properties.kernels.items.properties.name", ProofDocumentWords.KERNELS, false),
        ("proof-certificate.schema.json", "properties.dimensions.properties.execution_integrity.properties.result", ProofRunWords.EXECUTION_INTEGRITIES, false),
        ("proof-certificate.schema.json", "properties.dimensions.properties.execution_integrity.properties.binding", ProofRunWords.BINDINGS, false),
        ("proof-certificate.schema.json", "properties.dimensions.properties.source_provenance.properties.result", ProofRunWords.SOURCE_PROVENANCES, false),
        ("proof-certificate.schema.json", "properties.inputs.properties.form", ProofRunWords.FORMS, false),
        ("proof-certificate.schema.json", "properties.inputs.properties.export.properties.compression", ProofRunWords.COMPRESSIONS, false),
        ("proof-certificate.schema.json", "properties.recheck.properties.toolchains.items.properties.platform", ProofDocumentWords.PLATFORMS, false),
        ("proof-certificate.schema.json", "$defs.outcome", ProofResultWords.OUTCOMES, false),
        ("proof-certificate.schema.json", "$defs.execution", ProofResultWords.EXECUTIONS, false),
        ("proof-certificate.schema.json", "$defs.settled_by", ProofRunWords.SETTLED_BY, true),
        ("proof-certificate.schema.json", "$defs.precheck.properties.verdict", [ProofExportCodes.ACCEPTED, .. ProofRunRefusals.PRECHECK_CODES], false),
        ("proof-certificate.schema.json", "$defs.precheck.properties.duplicates_skipped_reason", ProofRunWords.DUPLICATES_SKIPPED_REASONS, false),
        ("proof-certificate.schema.json", "$defs.verification.properties.verification", ProofDocumentWords.FULL_VERIFICATIONS, false),
        ("proof-certificate.schema.json", "$defs.verification.properties.kernel", ProofDocumentWords.KERNELS, false),
        ("proof-report.schema.json", "properties.run.properties.mode", ProofDocumentWords.MODES, false),
        ("proof-report.schema.json", "properties.run.properties.binding", ProofRunWords.BINDINGS, false),
        ("proof-report.schema.json", "properties.run.properties.confirm.properties.mode", ProofRunWords.CONFIRM, false),
        ("proof-report.schema.json", "properties.replay.properties.outcome", ProofResultWords.OUTCOMES, false),
        ("proof-report.schema.json", "properties.replay.properties.execution", ProofResultWords.EXECUTIONS, false),
        ("proof-report.schema.json", "properties.replay.properties.assurance", ProofRunWords.ASSURANCES, false),
        ("proof-report.schema.json", "$defs.copies.items.properties.sandbox", ProofResultWords.SANDBOXES, false),
        ("proof-integrity.schema.json", "properties.summary.properties.binding", ProofRunWords.BINDINGS, false),
        ("proof-integrity.schema.json", "properties.fan_outs.items.properties.round", ProofRunWords.ROUNDS, false),
        ("proof-integrity.schema.json", "properties.disputes.items.properties.verification", ProofResultWords.VERIFICATIONS, false),
        ("proof-integrity.schema.json", "properties.disputes.items.properties.cause", ProofRunWords.DISPUTE_CAUSES, false),
        ("proof-integrity.schema.json", "properties.disputes.items.properties.outcome", ProofRunWords.DISPUTE_OUTCOMES, false),
        ("proof-integrity.schema.json", "properties.alarms.items", ProofRunWords.ALARMS, false),
        ("proof-provenance.schema.json", "properties.sandboxes.items", ProofResultWords.SANDBOXES, false),
        ("proof-capabilities.schema.json", "properties.platforms.items", ProofDocumentWords.PLATFORMS, false),
        ("proof-items.schema.json", "properties.expected", [ProofResultWords.ACCEPTED, ProofRunWords.NOT_ACCEPTED], false),
        ("proof-replay-manifest.schema.json", "properties.form", ProofRunWords.FORMS, false),
        ("proof-replay-manifest.schema.json", "properties.export.properties.compression", ProofRunWords.COMPRESSIONS, false),
        ("proof-challenge.schema.json", "properties.source", ProofRunWords.CHALLENGE_SOURCES, false)
    ];

    #endregion

    #region Sources

    private static IEnumerable<TestCaseData> Files()
    {
        return ProofDocumentRun.OUTPUTS.Values.Concat(ProofDocumentRun.INPUTS).Select(file => new TestCaseData(file).SetName($"{{m}}({file})"));
    }

    #endregion

    #region Words Tests

    [Test]
    public void EachMembersListIsTheModelsListInItsOrderTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var (file, path, words, empty) in LISTS)
            {
                var listed = Listed(At(Schema(file), path));
                Assert.That(listed, Is.EqualTo(empty ? [.. words, ""] : words.ToArray()), $"{file}: {path}");
            }
        });
    }

    [TestCaseSource(nameof(Files))]
    public void EveryListOfASchemaIsPartOfAListOfTheModelTest(string file)
    {
        var lists = Catalogue();

        Assert.Multiple(() =>
        {
            foreach (var (path, listed) in Lists(Schema(file)))
            {
                if (path.Contains("messages", StringComparison.Ordinal))
                    continue;

                var words = listed.Where(word => word.Length > 0).ToList();
                Assert.That(lists.Any(list => IsPartInOrder(words, list)), Is.True, $"{file}: {path} [{string.Join(", ", words)}] is part of no list of the model in its order");
            }
        });
    }

    [TestCaseSource(nameof(Files))]
    public void EveryCountByWordNamesExactlyAListOfTheModelTest(string file)
    {
        var lists = Catalogue();

        Assert.Multiple(() =>
        {
            foreach (var (path, words, most) in Counts(Schema(file)))
            {
                Assert.That(lists.Any(list => list.SequenceEqual(words, StringComparer.Ordinal)), Is.True, $"{file}: {path} names no list of the model");
                Assert.That(most, Is.EqualTo(words.Count), $"{file}: {path} is closed at its words");
            }
        });
    }

    [TestCaseSource(nameof(Files))]
    public void EveryFixedValueIsAWordADocumentOrASentenceOfTheModelTest(string file)
    {
        var known = Known();

        Assert.Multiple(() =>
        {
            foreach (var (path, value) in Constants(Schema(file)))
                Assert.That(known.Contains(value), Is.True, $"{file}: {path} is '{value}', which the model does not hold");
        });
    }

    [Test]
    public void TheCertificatesSentencesAreTheModelsTest()
    {
        var items = At(Schema("proof-certificate.schema.json"), "properties.messages.items.anyOf");
        var sentences = Listed(items[0]);
        var pattern = new ProofSchemaCheck(items[1]);
        var reasons = ProofResultWords.EXECUTIONS.Skip(1).Append(ProofRunWords.DISPUTED);

        Assert.Multiple(() =>
        {
            Assert.That(sentences, Is.EqualTo(new[]
            {
                ProofSentences.DECLARED, ProofSentences.COPIES_SHORT, ProofSentences.UNBOUND, ProofSentences.FAST_ONLY, ProofSentences.NATIVE, ProofSentences.KERNELS_DISAGREE,
                ProofSentences.FAST_INCOMPLETE, ProofSentences.STAGES_DISAGREE, ProofSentences.STAGES_DISAGREE_REJECTED
            }));

            foreach (var reason in reasons)
                Assert.That(pattern.IsValid(ProofDocumentRun.Parse(JsonSerializer.Serialize(ProofSentences.OneKernel(reason)))), Is.True, reason);
        });
    }

    [Test]
    public void TheCapabilitiesWordsAreEveryListTheWriterWritesTest()
    {
        var words = At(Schema("proof-capabilities.schema.json"), "properties.words");
        var written = ProofDocumentRun.Parse(ProofDocumentRun.Text(stream => ProofCapabilitiesWriter.Write(stream, ProofDocumentSamples.Capabilities()))).GetProperty("words");

        Assert.Multiple(() =>
        {
            Assert.That(Listed(words.GetProperty("required")), Is.EqualTo(ProofCapabilitiesWriter.WORDS.Select(list => list.Name)));
            foreach (var (name, list) in ProofCapabilitiesWriter.WORDS)
                Assert.That(Listed(written.GetProperty(name)), Is.EqualTo(list), name);
        });
    }

    [Test]
    public void TheChallengesOptionsAreTheAllowListTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Names(At(Schema("proof-certificate.schema.json"), "$defs.challenge_options.properties")), Is.EqualTo(ProofInputLimits.CHALLENGE_OPTIONS));
            Assert.That(Names(At(Schema("proof-challenge.schema.json"), "properties.options.properties")), Is.EqualTo(ProofInputLimits.CHALLENGE_OPTIONS));
        });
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
    [TestCase("proof-certificate.schema.json", "$defs.challenge_options.properties.maxHeartbeats.maximum", ProofInputLimits.CHALLENGE_MAX_HEARTBEATS)]
    [TestCase("proof-certificate.schema.json", "$defs.verification.properties.ending.properties.message.maxLength", ProofResultWords.MAX_MESSAGE_CHARACTERS)]
    [TestCase("proof-certificate.schema.json", "properties.refusal.properties.message.maxLength", ProofResultWords.MAX_MESSAGE_CHARACTERS)]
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
    [TestCase("proof-challenge.schema.json", "properties.modules.maxItems", ProofInputLimits.CHALLENGE_MODULES)]
    [TestCase("proof-challenge.schema.json", "properties.modules.items.properties.text.maxLength", ProofLangLimits.MODULE_BYTES)]
    [TestCase("proof-challenge.schema.json", "properties.theorems.maxItems", ProofExportLimits.THEOREMS)]
    [TestCase("proof-challenge.schema.json", "properties.thread_stack_kb.maximum", ProofInputLimits.THREAD_STACK_KB)]
    [TestCase("proof-challenge.schema.json", "properties.options.properties.maxHeartbeats.maximum", ProofInputLimits.CHALLENGE_MAX_HEARTBEATS)]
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
            Assert.That(schema.GetProperty("$id").GetString(), Is.EqualTo($"https://github.com/OmnibusCloud/Controllers/{folder}/{file}"));
            Assert.That(schema.GetProperty("additionalProperties").GetBoolean(), Is.False, "closed");
            var document = ProofDocumentRun.OUTPUTS.FirstOrDefault(output => output.Value == file).Key;
            if (document is not null && document != ProofDocumentWords.RESULTS)
                Assert.That(At(schema, "properties.schema.const").GetString(), Is.EqualTo(document));
        });
    }

    #endregion

    #region Tools

    private static JsonElement Schema(string file)
    {
        var folder = ProofDocumentRun.INPUTS.Contains(file) ? ProofDocumentRun.MODEL_DOCS : ProofDocumentRun.CONTROLLER_DOCS;
        return ProofDocumentRun.Parse(File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), folder, file)));
    }

    /// <summary>The element at a path of names, with [n] for an item of a list.</summary>
    private static JsonElement At(JsonElement root, string path)
    {
        var current = root;
        foreach (var part in path.Split('.'))
        {
            var bracket = part.IndexOf('[', StringComparison.Ordinal);
            var name = bracket < 0 ? part : part[..bracket];
            current = current.GetProperty(name);
            if (bracket >= 0)
                current = current[int.Parse(part[(bracket + 1)..^1], System.Globalization.CultureInfo.InvariantCulture)];
        }

        return current;
    }

    private static string[] Listed(JsonElement element)
    {
        var list = element.ValueKind == JsonValueKind.Object ? element.GetProperty("enum") : element;
        return [.. list.EnumerateArray().Where(word => word.ValueKind == JsonValueKind.String).Select(word => word.GetString()!)];
    }

    private static string[] Names(JsonElement element)
    {
        return [.. element.EnumerateObject().Select(member => member.Name)];
    }

    private static List<IReadOnlyList<string>> Catalogue()
    {
        var lists = WORD_CLASSES
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(field => typeof(IReadOnlyList<string>).IsAssignableFrom(field.FieldType))
            .Select(field => (IReadOnlyList<string>)field.GetValue(null)!)
            .Concat(ProofCapabilitiesWriter.WORDS.Select(list => list.Words))
            .ToList();

        // The lists the documents join: the pre-check's codes with the certificate's, and the
        // pre-check's verdict with its codes.
        lists.Add([.. ProofRunRefusals.PRECHECK_CODES, .. ProofRunRefusals.CERTIFICATE_CODES]);
        lists.Add([ProofExportCodes.ACCEPTED, .. ProofRunRefusals.PRECHECK_CODES]);
        lists.Add([ProofDocumentWords.PROGRAM_COMPARATOR, ProofDocumentWords.PROGRAM_NANODA, ProofDocumentWords.PROGRAM_LEANCHECKER]);
        lists.Add([.. ProofCapabilitiesWriter.WORDS.Select(list => list.Name)]);
        return lists;
    }

    private static HashSet<string> Known()
    {
        var known = WORD_CLASSES.Append(typeof(ProofSentences))
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetValue(null)!)
            .ToHashSet(StringComparer.Ordinal);

        known.UnionWith(Catalogue().SelectMany(list => list));
        known.Add("");
        return known;
    }

    private static bool IsPartInOrder(IReadOnlyList<string> part, IReadOnlyList<string> list)
    {
        var at = 0;
        foreach (var word in part)
        {
            while (at < list.Count && !string.Equals(list[at], word, StringComparison.Ordinal))
                at++;

            if (at++ >= list.Count)
                return false;
        }

        return true;
    }

    /// <summary>Every list of words a schema holds, with its path: an "enum" anywhere.</summary>
    private static IEnumerable<(string Path, string[] Words)> Lists(JsonElement schema)
    {
        return Walk(schema).Where(node => node.Element.ValueKind == JsonValueKind.Object && node.Element.TryGetProperty("enum", out _))
            .Select(node => (node.Path, Listed(node.Element)));
    }

    /// <summary>Every count by word: an object closed by maxProperties at the words it requires.</summary>
    private static IEnumerable<(string Path, List<string> Words, int Most)> Counts(JsonElement schema)
    {
        return Walk(schema)
            .Where(node => node.Element.ValueKind == JsonValueKind.Object && node.Element.TryGetProperty("maxProperties", out _))
            .Select(node => (node.Path, Listed(node.Element.GetProperty("required")).ToList(), node.Element.GetProperty("maxProperties").GetInt32()));
    }

    /// <summary>Every fixed text a schema holds, with its path.</summary>
    private static IEnumerable<(string Path, string Value)> Constants(JsonElement schema)
    {
        return Walk(schema)
            .Where(node => node.Element.ValueKind == JsonValueKind.Object && node.Element.TryGetProperty("const", out var value) && value.ValueKind == JsonValueKind.String)
            .Select(node => (node.Path, node.Element.GetProperty("const").GetString()!));
    }

    /// <summary>Every part of a schema with its path, walked with a stack of its own.</summary>
    private static IEnumerable<(string Path, JsonElement Element)> Walk(JsonElement root)
    {
        var pending = new Stack<(string Path, JsonElement Element)>();
        pending.Push(("", root));
        while (pending.Count > 0)
        {
            var (path, element) = pending.Pop();
            yield return (path, element);
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var member in element.EnumerateObject())
                    pending.Push((path.Length == 0 ? member.Name : $"{path}.{member.Name}", member.Value));
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                var index = 0;
                foreach (var item in element.EnumerateArray())
                    pending.Push(($"{path}[{index++}]", item));
            }
        }
    }

    #endregion
}
