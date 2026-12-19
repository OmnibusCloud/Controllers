using System.Reflection;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The schemas held to the model, word for word and number for number, so that nothing a schema
/// lists is typed a second time without a check: each member's list of words is the model's list in
/// its order; every list of a conditional is a part of one of the model's lists in that list's
/// order; every count by word names exactly a list of the model; every fixed value is a word, a
/// document's name or a fixed sentence of the model; every bound a schema states is the model's
/// constant (<see cref="ProofSchemaBoundsTests"/>).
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
        ("proof-results.schema.json", "properties.recheck.properties.reason", ProofRunWords.RECHECK_REASONS, false),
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
        ("proof-certificate.schema.json", "properties.dimensions.properties.statement_integrity.properties.checked_by", ProofRunWords.CHECKED_BY, false),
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
        ("proof-certificate.schema.json", "$defs.statement_check.properties.outcome", ProofRunWords.STATEMENT_CHECK_OUTCOMES, false),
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
        ("proof-integrity.schema.json", "properties.disputes.items.properties.before", [ProofResultWords.ACCEPTED, .. ProofSample.ELIGIBLE], true),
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
                ProofSentences.DECLARED, ProofSentences.NOTATION, ProofSentences.COPIES_SHORT, ProofSentences.UNBOUND, ProofSentences.FAST_ONLY, ProofSentences.NATIVE, ProofSentences.KERNELS_DISAGREE,
                ProofSentences.FAST_INCOMPLETE, ProofSentences.STAGES_DISAGREE, ProofSentences.STAGES_DISAGREE_REJECTED
            }));

            foreach (var reason in reasons)
                Assert.That(pattern.IsValid(ProofDocumentRun.Parse(JsonSerializer.Serialize(ProofSentences.OneKernel(reason)))), Is.True, reason);

            // A verification no machine of the group could hold: under its packages' cap, or without one, the memory it needs; in GiB to one decimal.
            var unheld = new ProofSchemaCheck(items[2]);
            var needed = new ProofSchemaCheck(items[3]);
            foreach (var verification in new[] { "profile", "challenge_export", "export_compiled", "fast", "compare", "kernel" })
            {
                foreach (var bytes in new[] { 1L << 30, 14_925_655_244L, 9_341_553_459L, 24L << 30 })
                {
                    Assert.That(unheld.IsValid(ProofDocumentRun.Parse(JsonSerializer.Serialize(ProofSentences.Unheld(verification, bytes)))), Is.True, $"cap: {verification} {bytes}");
                    Assert.That(needed.IsValid(ProofDocumentRun.Parse(JsonSerializer.Serialize(ProofSentences.UnheldNeed(verification, bytes)))), Is.True, $"need: {verification} {bytes}");
                }
            }

            Assert.That(ProofSentences.Unheld("compare", 14_925_655_244L), Is.EqualTo("No machine of the group could hold compare under its memory cap of 13.9 GiB: it did not run."));
            Assert.That(ProofSentences.UnheldNeed("export_compiled", 9_341_553_459L), Is.EqualTo("No machine of the group had the 8.7 GiB of memory export_compiled needs: it did not run."));
            Assert.That(unheld.IsValid(ProofDocumentRun.Parse(JsonSerializer.Serialize("No machine of the group could hold check under its memory cap of 13.9 GiB: it did not run."))), Is.False,
                "a word that is no verification of a replay");
            Assert.That(needed.IsValid(ProofDocumentRun.Parse(JsonSerializer.Serialize("No machine of the group had the 13.9 GiB of memory check needs: it did not run."))), Is.False,
                "a word that is no verification of a replay");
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

    #region Tools

    /// <summary>A schema of the controller's or the model package's docs/, by its file.</summary>
    internal static JsonElement Schema(string file)
    {
        var folder = ProofDocumentRun.INPUTS.Contains(file) ? ProofDocumentRun.MODEL_DOCS : ProofDocumentRun.CONTROLLER_DOCS;
        return ProofDocumentRun.Parse(File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), folder, file)));
    }

    /// <summary>The element at a path of names, with [n] for an item of a list.</summary>
    internal static JsonElement At(JsonElement root, string path)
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
