using System.Text.Json;
using System.Text.RegularExpressions;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Tests.Docs;

/// <summary>
/// The words of the documents an application author reads, held to the words the code defines:
/// every refusal word, outcome and alarm the code defines is on the application page, the tables
/// that explain them hold exactly the code's lists in the code's order, and no word in the shape of
/// one (a lowercase name with an underscore) appears on the two pages that the code does not define
/// as a word, a field of a schema, or an option. A word added to a list fails here until the page
/// explains it; a word the page invents fails here too.
/// </summary>
[TestFixture]
public sealed class ProofDocumentWordsTests
{
    #region Constants

    private const string APPLICATION = "Proof/OutWit.Controller.AI.Proof/docs/application.md";
    private const string CAPABILITIES = "Proof/OutWit.Controller.AI.Proof/docs/capabilities.md";
    private const string DOCS = "Proof/OutWit.Controller.AI.Proof/docs";
    private const string MODEL_DOCS = "Proof/OutWit.Controller.AI.Proof.Model/docs";
    private const string VOCABULARY = "Proof/OutWit.Controller.AI.Proof.Model/Documents/proof.schema.json";

    /// <summary>A word in the shape of the documents' words: lowercase, with an underscore.</summary>
    private const string WORD_SHAPE = "^[a-z][a-z0-9]*(_[a-z0-9]+)+$";

    /// <summary>
    /// The names in that shape the pages use that are no word, field or option of a document: the
    /// program a certificate's recipe runs, and Lean's own tactic of a native evaluation.
    /// </summary>
    private static readonly string[] OTHER_NAMES = ["nanoda_bin", "native_decide"];

    #endregion

    #region Refusal Tests

    [Test]
    public void EveryCodeOfARowIsExplainedOnceInTheCodesOrderTest()
    {
        var table = ProofMarkdown.Table(ProofMarkdown.Read(APPLICATION), "### Every code of a row");
        var expected = ProofRunRefusals.SANITIZER_CODES.Select(code => (ProofRunWords.REFUSED, code))
            .Concat(ProofRunRefusals.NO_RESULT_CODES.Select(code => (ProofRunWords.NO_RESULT, code)))
            .Concat(ProofRunWords.DISPUTES_STANDING.Select(code => (ProofRunWords.DISPUTED, code))).ToList();
        var written = table.Rows.Select(row => (ProofMarkdown.Codes(row[0]).Single(), ProofMarkdown.Codes(row[1]).Single())).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(expected), "a row for every code a status has, in the code's order, and none beside them");
            Assert.That(table.Column(2), Has.All.Not.Empty, "each code has its sentence");
            Assert.That(Cell(table, "`row_too_long`"), Does.Contain($"longer than {ProofInputLimits.ITEM_LINE_BYTES >> 20} MiB"));
            Assert.That(Cell(table, "`id_invalid`"), Does.Contain($"1 to {ProofInputLimits.ID_CHARACTERS} of"));
            Assert.That(Cell(table, "`too_many_items`"), Does.Contain($"the item after the {ProofMarkdown.Number(ProofInputLimits.ITEMS)}th"));
            Assert.That(Cell(table, "`set_too_large`"), Does.Contain($"the line that passes {ProofInputLimits.ITEM_SET_BYTES >> 30} GiB"));
        });
    }

    [Test]
    public void EveryRefusalOfACertificateIsExplainedOnceWhereItIsFoundTest()
    {
        var table = ProofMarkdown.Table(ProofMarkdown.Read(APPLICATION), "### Every refusal of a certificate");
        var expected = ProofRunRefusals.PRECHECK_CODES.Concat(ProofRunRefusals.CERTIFICATE_CODES).Select(code => (code, ProofRunRefusals.PlaceOf(code))).ToList();
        var written = table.Rows.Select(row => (ProofMarkdown.Codes(row[0]).Single(), ProofMarkdown.Codes(row[1]).Single())).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(expected), "a row for every refusal a certificate states, where it is found, in the code's order");
            Assert.That(table.Column(1).SelectMany(ProofMarkdown.Codes).Distinct(), Is.EquivalentTo(ProofRunRefusals.PLACES), "every place");
            Assert.That(table.Column(2), Has.All.Not.Empty, "each refusal has its sentence");
            Assert.That(Cell(table, "`line_too_long`"), Does.Contain($"{ProofExportLimits.LINE_BYTES >> 20} MiB"));
            Assert.That(Cell(table, "`literal_too_long`"), Does.Contain($"{ProofMarkdown.Number(ProofExportLimits.LITERAL_DIGITS)} digits"));
            Assert.That(Cell(table, "`term_too_deep`"), Does.Contain(ProofMarkdown.Number(ProofExportLimits.TERM_DEPTH)));
        });
    }

    [Test]
    public void TheAlarmsAreTheCodesListInItsOrderEachWithWhatToDoTest()
    {
        var table = ProofMarkdown.Table(ProofMarkdown.Read(APPLICATION), "## 6. When a run is alarming");

        Assert.Multiple(() =>
        {
            Assert.That(table.Column(0).SelectMany(ProofMarkdown.Codes), Is.EqualTo(ProofRunWords.ALARMS), "every alarm, in the integrity document's order");
            Assert.That(table.Header, Is.EqualTo(new[] { "Alarm", "When", "What a person does" }));
            Assert.That(table.Column(1), Has.All.Not.Empty, "when each is raised");
            Assert.That(table.Column(2), Has.All.Not.Empty, "what a person does about each");
        });
    }

    [Test]
    public void TheDimensionsAreTheCodesListsTest()
    {
        var table = ProofMarkdown.Table(ProofMarkdown.Read(APPLICATION), "### The five dimensions");
        var expected = new Dictionary<string, IReadOnlyList<string>>
        {
            ["statement_integrity"] = ProofRunWords.STATEMENT_INTEGRITIES,
            ["axiom_integrity"] = ProofRunWords.AXIOM_INTEGRITIES,
            ["kernel_verification"] = ProofRunWords.KERNEL_VERIFICATIONS,
            ["execution_integrity"] = ProofRunWords.EXECUTION_INTEGRITIES,
            ["source_provenance"] = ProofRunWords.SOURCE_PROVENANCES
        };

        Assert.Multiple(() =>
        {
            Assert.That(table.Column(0).Select(cell => ProofMarkdown.Codes(cell).Single()), Is.EqualTo(Schema(DOCS + "/proof-certificate.schema.json").GetProperty("properties").GetProperty("dimensions").GetProperty("properties").EnumerateObject().Select(property => property.Name)),
                "the certificate's five dimensions, in its order");
            foreach (var row in table.Rows)
                Assert.That(ProofMarkdown.Codes(row[1]), Is.EqualTo(expected[ProofMarkdown.Codes(row[0]).Single()]), row[0]);

            Assert.That(ProofMarkdown.Codes(table.Row("`kernel_verification`")[2]), Is.SupersetOf(ProofRunWords.KERNEL_SCOPES), "the scopes of a kernel verification");
        });
    }

    #endregion

    #region Word Tests

    [Test]
    public void EveryRefusalWordOutcomeAndAlarmTheCodeDefinesIsOnThePageTest()
    {
        var page = ProofMarkdown.ProseCodes(ProofMarkdown.Read(APPLICATION)).ToHashSet(StringComparer.Ordinal);
        var lists = new Dictionary<string, IReadOnlyList<string>>
        {
            ["sanitizer codes"] = ProofRunRefusals.SANITIZER_CODES,
            ["pre-check codes"] = ProofRunRefusals.PRECHECK_CODES,
            ["certificate refusals"] = ProofRunRefusals.CERTIFICATE_CODES,
            ["refusal places"] = ProofRunRefusals.PLACES,
            ["no-result codes"] = ProofRunRefusals.NO_RESULT_CODES,
            ["results refused"] = ProofRunRefusals.RESULTS_REFUSED,
            ["node faults"] = ProofResultWords.NODE_FAULTS,
            ["confirmation codes"] = ProofRunWords.CONFIRMATION_CODES,
            ["disputes standing"] = ProofRunWords.DISPUTES_STANDING,
            ["outcomes"] = ProofResultWords.OUTCOMES,
            ["executions"] = ProofResultWords.EXECUTIONS,
            ["verdicts"] = ProofResultWords.VERDICTS,
            ["row executions"] = ProofResultWords.ROW_EXECUTIONS,
            ["statuses"] = ProofRunWords.STATUSES,
            ["assurances"] = ProofRunWords.ASSURANCES,
            ["assurance reasons"] = ProofRunWords.ASSURANCE_REASONS,
            ["confirmations"] = ProofRunWords.CONFIRMATIONS,
            ["counted"] = ProofRunWords.COUNTED,
            ["statement integrity"] = ProofRunWords.STATEMENT_INTEGRITIES,
            ["axiom integrity"] = ProofRunWords.AXIOM_INTEGRITIES,
            ["kernel verification"] = ProofRunWords.KERNEL_VERIFICATIONS,
            ["execution integrity"] = ProofRunWords.EXECUTION_INTEGRITIES,
            ["source provenance"] = ProofRunWords.SOURCE_PROVENANCES,
            ["challenge sources"] = ProofRunWords.CHALLENGE_SOURCES,
            ["settled by"] = ProofRunWords.SETTLED_BY,
            ["alarms"] = ProofRunWords.ALARMS
        };

        Assert.Multiple(() =>
        {
            foreach (var (name, words) in lists)
            {
                foreach (var word in words)
                    Assert.That(page, Does.Contain(word), $"the {name}' word '{word}' is not on {APPLICATION}");
            }
        });
    }

    [TestCase(APPLICATION)]
    [TestCase(CAPABILITIES)]
    public void NoWordOfThePageIsOneTheCodeDoesNotDefineTest(string document)
    {
        var known = Known();
        var unknown = ProofMarkdown.ProseCodes(ProofMarkdown.Read(document)).Where(code => Regex.IsMatch(code, WORD_SHAPE)).Where(code => !known.Contains(code)).Distinct().ToList();

        Assert.That(unknown, Is.Empty, $"{document} names words no list, schema or option of the code has");
    }

    [Test]
    public void WhatTheUserCanDoNamesWordsTheDocumentsSayTest()
    {
        var page = ProofMarkdown.Read(APPLICATION);
        var known = Known();

        Assert.Multiple(() =>
        {
            foreach (var heading in new[] { "### What the user can do", "### What the user can do with a certificate" })
            {
                foreach (var row in ProofMarkdown.Table(page, heading).Rows)
                {
                    Assert.That(ProofMarkdown.Codes(row[0]), Is.Not.Empty.And.SubsetOf(known), $"'{row[0]}' names words a document says");
                    foreach (var name in ProofMarkdown.Codes(row[1]).Where(code => Regex.IsMatch(code, WORD_SHAPE)))
                        Assert.That(known, Does.Contain(name), $"'{name}' is an option, a field or a word of the documents");
                }
            }
        });
    }

    #endregion

    #region Field Tests

    [Test]
    public void TheFieldsOfARowAreTheResultsSchemasTest()
    {
        var table = ProofMarkdown.Table(ProofMarkdown.Read(APPLICATION), "### A row of the results");
        var fields = Schema(DOCS + "/proof-results.schema.json").GetProperty("properties").EnumerateObject().Select(property => property.Name);

        Assert.That(table.Column(0).SelectMany(ProofMarkdown.Codes), Is.EquivalentTo(fields), "a row of the table for every field of a row, each once");
    }

    [Test]
    public void TheFieldsOfACertificateAreItsSchemasTest()
    {
        var table = ProofMarkdown.Table(ProofMarkdown.Read(APPLICATION), "### The documents of a replay");
        var fields = Schema(DOCS + "/proof-certificate.schema.json").GetProperty("properties").EnumerateObject().Select(property => property.Name);

        Assert.That(table.Column(0).SelectMany(ProofMarkdown.Codes), Is.EqualTo(fields), "a row of the table for every field of a certificate, in its order");
    }

    #endregion

    #region Tools

    private static string Cell(ProofMarkdownTable table, string code)
    {
        return table.Rows.Single(row => row.Any(cell => cell == code))[^1];
    }

    private static JsonElement Schema(string path)
    {
        using var document = JsonDocument.Parse(ProofMarkdown.Read(path));
        return document.RootElement.Clone();
    }

    /// <summary>Every word of every list, the lists' names, every field of every schema of the documents and of the vocabulary, and the options' names.</summary>
    private static HashSet<string> Known()
    {
        var known = new HashSet<string>(ProofCapabilitiesWriter.WORDS.SelectMany(list => list.Words.Append(list.Name)), StringComparer.Ordinal);
        var schemas = Directory.GetFiles(ProofMarkdown.PathOf(DOCS), "*.schema.json").Select(file => $"{DOCS}/{Path.GetFileName(file)}")
            .Concat(Directory.GetFiles(ProofMarkdown.PathOf(MODEL_DOCS), "*.schema.json").Select(file => $"{MODEL_DOCS}/{Path.GetFileName(file)}"))
            .Append(VOCABULARY);
        foreach (var schema in schemas)
            known.UnionWith(Fields(Schema(schema)));

        known.UnionWith(Options());
        known.UnionWith(OTHER_NAMES);
        return known;
    }

    /// <summary>The names the documents give the options.</summary>
    private static HashSet<string> Options()
    {
        var capabilities = Schema(DOCS + "/proof-capabilities.schema.json").GetProperty("properties").GetProperty("defaults").GetProperty("properties");
        return [.. capabilities.EnumerateObject().SelectMany(mode => Fields(mode.Value))];
    }

    /// <summary>The names of the properties a schema defines, at any depth.</summary>
    private static IEnumerable<string> Fields(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (property.Name == "properties" && property.Value.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var field in property.Value.EnumerateObject())
                            yield return field.Name;
                    }

                    foreach (var nested in Fields(property.Value))
                        yield return nested;
                }

                break;
            case JsonValueKind.Array:
                foreach (var nested in element.EnumerateArray().SelectMany(Fields))
                    yield return nested;

                break;
        }
    }

    #endregion
}
