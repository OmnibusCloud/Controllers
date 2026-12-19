using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Tests.Documents;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.ItemSet;

/// <summary>
/// The reader against the documents on both its sides: a line is taken exactly when the published schema
/// of an item allows it, as far as a schema can tell; every row it refuses is written into the results as
/// their schema says; the committed example set reads.
/// </summary>
[TestFixture]
public sealed class ProofItemSetContractTests
{
    #region Constants

    private const string EXAMPLE = "Proof/OutWit.Controller.AI.Proof/docs/examples/items.jsonl";

    private static readonly string[] NEEDED = ["id", "challenge", "solution"];

    /// <summary>Values of every kind, as JSON, each given to every field.</summary>
    private static readonly string[] VALUES =
    [
        "null", "true", "1", "1.5", "{}", "{\"a\":1}", "[]", "[\"Nat\"]", "[\"Nat\",\"Real\"]", "[\"\"]", "[null]", "[[]]", "\"\"", "\"a\"", "\"a b\"", "\"a/b\"", "\"-\"", "\"_.Z9\"", "\"\\u0061\"",
        "\"accepted\"", "\"not_accepted\"", "\"none\"", "\"ACCEPTED\"",
        $"\"{new string('a', 64)}\"", $"\"{new string('a', 65)}\"", $"\"{new string('a', 256)}\"", $"\"{new string('a', 257)}\"",
        $"\"{string.Concat(Enumerable.Repeat("\\ud835\\udd38", 256))}\"", $"\"{string.Concat(Enumerable.Repeat("\\ud835\\udd38", 257))}\"",
        $"[{string.Join(',', Enumerable.Repeat("\"Nat\"", 16))}]", $"[{string.Join(',', Enumerable.Repeat("\"Nat\"", 17))}]"
    ];

    #endregion

    #region Schema Tests

    [TestCase("id", true)]
    [TestCase("challenge", false)]
    [TestCase("solution", false)]
    [TestCase("open", true)]
    [TestCase("expected", true)]
    [TestCase("tags", true)]
    [TestCase("more", true)]
    public void AValueIsTakenExactlyWhenTheSchemaAllowsItTest(string field, bool isSchemaWhole)
    {
        var schema = ProofDocumentRun.InputSchema("proof-items.schema.json");
        var (allowed, refused) = (0, 0);

        Assert.Multiple(() =>
        {
            foreach (var value in VALUES)
            {
                var line = Line(field, value);
                var valid = schema.IsValid(ProofDocumentRun.Parse(line));
                var row = ProofItemSets.Read(line).Rows.Single();
                allowed += valid ? 1 : 0;
                refused += valid ? 0 : 1;

                // A schema cannot read Lean: what it allows of the two texts the language layer may still refuse.
                if (isSchemaWhole)
                    Assert.That(row.IsAccepted, Is.EqualTo(valid), $"{field}: {value[..Math.Min(value.Length, 60)]}: {row.Refusal?.Code}");
                else
                    Assert.That(row.IsAccepted && !valid, Is.False, $"{field}: {value[..Math.Min(value.Length, 60)]}");

                if (valid && !row.IsAccepted)
                    Assert.That(ProofRefusalCodes.All, Does.Contain(row.Refusal!.Code), "refused by the language layer alone");
            }
        });
        Assert.That(refused, Is.GreaterThan(5));
        Assert.That(allowed, field == "more" ? Is.Zero : Is.GreaterThan(0));
    }

    [Test]
    public void AFieldIsNeededExactlyWhenTheSchemaNeedsItTest()
    {
        var schema = ProofDocumentRun.InputSchema("proof-items.schema.json");

        Assert.Multiple(() =>
        {
            foreach (var missing in NEEDED.Append(""))
            {
                var line = "{" + string.Join(',', NEEDED.Where(field => field != missing).Select(field => $"\"{field}\":{Honest(field)}")) + "}";
                Assert.That(ProofItemSets.Read(line).Rows.Single().IsAccepted, Is.EqualTo(schema.IsValid(ProofDocumentRun.Parse(line))), line);
            }
        });
    }

    [Test]
    public void TheSchemaStatesTheSetsLimitsTest()
    {
        var description = JsonDocument.Parse(File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), "Proof/OutWit.Controller.AI.Proof.Model/docs/proof-items.schema.json"))).RootElement.GetProperty("description").GetString();

        Assert.That(description, Does.Contain($"at most {ProofInputLimits.ITEMS:N0} items and {ProofInputLimits.ITEM_SET_BYTES >> 30} GiB").And.Contain($"a line at most {ProofInputLimits.ITEM_LINE_BYTES >> 20} MiB"));
    }

    #endregion

    #region Results Tests

    [Test]
    public void EveryRowTheReaderRefusesIsWrittenIntoTheResultsTest()
    {
        var wide = string.Concat(Enumerable.Repeat("\\ud835\\udd38", 256));
        var lines = new[]
        {
            "{", "{\"id\":\"a\",\"tags\":\"t\",\"tags\":\"t\"}", new string(' ', ProofInputLimits.ITEM_LINE_BYTES) + "{", ProofItemSets.Line("a b", $",\"tags\":\"{wide}\",\"expected\":\"accepted\""),
            ProofItemSets.Line("a"), "{\"id\":\"b\"}", ProofItemSets.Line("c", ",\"open\":5"), ProofItemSets.Line("d", ",\"more\":5"), ProofItemSets.Line("e", challenge: new string('x', 20_000)),
            ProofItemSets.Line("f", ",\"open\":[\"Nat\\t\"]"), ProofItemSets.Line("g", solution: "by /-"), ProofItemSets.Line("h", solution: "by simp\n#eval 1"),
            ProofItemSets.Line("i", solution: "@[simp] theorem foo (n : Nat) : n + 0 = n := by simp"), ProofItemSets.Line("j", solution: "by set_option maxHeartbeats 5 in simp"),
            ProofItemSets.Line("k", solution: ProofLangRuns.DECLARATION + "\ntheorem b : True := trivial"), ProofItemSets.Line("l", solution: "theorem b : True := trivial"),
            ProofItemSets.Line("m", challenge: "theorem b : True := trivial"), ProofItemSets.Line("n")
        };
        var schema = ProofDocumentRun.Schema(ProofDocumentWords.RESULTS);
        var codes = new List<string>();

        foreach (var (maxItems, maxBytes) in new[] { (lines.Length - 1, ProofInputLimits.ITEM_SET_BYTES), (ProofInputLimits.ITEMS, string.Join('\n', lines).Length - 1L) })
        {
            var (rows, _) = ProofItemSets.Read(string.Join('\n', lines), maxBytes, maxItems);
            var tally = new ProofCheckTally();
            foreach (var row in rows)
            {
                Assert.That(row.IsAccepted, Is.False, $"line {row.Line}");
                using var written = new MemoryStream();
                ProofResultsWriter.Write(written, Refused(row), tally);
                var json = JsonDocument.Parse(written.ToArray()).RootElement;
                codes.Add(row.Refusal!.Code);

                Assert.Multiple(() =>
                {
                    Assert.That(schema.IsValid(json), Is.True, json.GetRawText());
                    Assert.That(json.GetProperty("message").GetString(), Is.EqualTo(row.Refusal.Reason), "no sentence of the reader's is withheld or cut");
                    Assert.That((json.GetProperty("id").GetString(), json.GetProperty("tags").GetString(), json.GetProperty("expected").GetString()), Is.EqualTo((row.Id, row.Tags, row.Expected)));
                });
            }

            Assert.That(tally.Truncated, Is.True);
        }

        Assert.That(codes.Distinct(), Is.EquivalentTo(ProofRunRefusals.SANITIZER_CODES), "every code of the contract");
    }

    #endregion

    #region Example Tests

    [Test]
    public void TheCommittedExampleSetReadsTest()
    {
        var schema = ProofDocumentRun.InputSchema("proof-items.schema.json");
        var bytes = File.ReadAllBytes(Path.Combine(ProofTestPaths.SolutionRoot(), EXAMPLE));
        var (rows, summary) = ProofItemSets.Read(bytes);

        Assert.That(rows, Is.Not.Empty);
        Assert.That(summary.BytesRead, Is.EqualTo(bytes.Length));
        foreach (var line in File.ReadLines(Path.Combine(ProofTestPaths.SolutionRoot(), EXAMPLE)))
            Assert.That(schema.IsValid(ProofDocumentRun.Parse(line)), Is.True, line);

        // The example's results say the same of the item the set refuses.
        Assert.That(rows.Where(row => !row.IsAccepted).Select(row => (row.Id, row.Refusal!.Code, row.Refusal.Field, row.Refusal.Line)), Is.EqualTo(new[] { ("evil-eval", ProofRefusalCodes.COMMAND_NOT_ALLOWED, "solution", 1) }));
    }

    #endregion

    #region Tools

    private static string Line(string field, string value)
    {
        var fields = NEEDED.Where(needed => needed != field).Select(needed => $"\"{needed}\":{Honest(needed)}").Append($"\"{field}\":{value}");
        return "{" + string.Join(',', fields) + "}";
    }

    private static string Honest(string field)
    {
        return field switch
        {
            "id" => "\"a\"",
            "challenge" => ProofItemSets.Json(ProofItemSets.CHALLENGE),
            _ => ProofItemSets.Json(ProofItemSets.SOLUTION)
        };
    }

    private static ProofResultsRowData Refused(ProofItemSetRow row)
    {
        return new ProofResultsRowData
        {
            Index = row.Index,
            Id = row.Id,
            Tags = row.Tags,
            Refusal = row.Refusal,
            State = new ProofRowStateData { Status = ProofRunWords.REFUSED, Code = row.Refusal!.Code, Expected = row.Expected }
        };
    }

    #endregion
}
