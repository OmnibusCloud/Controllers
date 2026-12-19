using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Tests.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Documents;

/// <summary>
/// The results of a check run as the writer writes them: every row state the settlement can reach
/// writes a row the schema takes; the contract's two example rows come out member for member; a row
/// that is not the contract's (out of the set's order, without the answer its settlement names, a
/// refusal of another code) is refused before a byte is written; a message that still names a path
/// of a machine is withheld, and a message is cut at 1,024 characters.
/// </summary>
[TestFixture]
public sealed class ProofResultsWriterTests
{
    #region Constants

    /// <summary>The contract's accepted, confirmed row, the export's digest written out, which the accepted rows' sample chose and two more machines agreed with.</summary>
    private const string ACCEPTED_ROW = """
        {"index":0,"id":"numina-04217","status":"ok","code":"","message":"","field":"","line":0,"verdict":"accepted","execution":"completed","error":null,"error_kind":"","errors":0,"axioms":["Classical.choice","Quot.sound","propext"],"heartbeats":48213,"path":"pool","export_sha256":"DIGEST","confirmation":{"result":"confirmed","scope":"artifact","code":"","copies":2,"machines":2,"settled_by":"copies"},"counted":"verified","recheck":{"reason":"sample","result":"agree","verdict":"accepted","copies":2,"machines":2},"copies":3,"settled_by":"copies","assurance":"complete","expected":"none","expected_agreement":"n/a","tags":""}
        """;

    /// <summary>The contract's refused row.</summary>
    private const string REFUSED_ROW = """
        {"index":1,"id":"evil-eval","status":"refused","code":"command_not_allowed","message":"This is a command of a hash sign, which runs while Lean reads the text. A text holds none.","field":"solution","line":1,"verdict":"none","execution":"none","error":null,"error_kind":"","errors":0,"axioms":[],"heartbeats":null,"path":"none","export_sha256":null,"confirmation":{"result":"none","scope":"artifact","code":"","copies":0,"machines":0,"settled_by":""},"counted":"none","recheck":null,"copies":0,"settled_by":"","assurance":"complete","expected":"none","expected_agreement":"n/a","tags":""}
        """;

    #endregion

    #region Sources

    private static IEnumerable<TestCaseData> Families()
    {
        return ProofRowCombinations.Families().Select(family => new TestCaseData(family).SetName($"{{m}}({family})"));
    }

    #endregion

    #region Example Tests

    [Test]
    public void TheContractsTwoExampleRowsComeOutMemberForMemberTest()
    {
        var rows = ProofDocumentSamples.CheckRows();
        var written = ProofDocumentRun.Check(rows, ProofDocumentSamples.CheckProvenance(), ProofDocumentSamples.CheckLedger(), ProofDocumentSamples.CheckOptions(),
            ProofDocumentSamples.CheckProfile()).Results;

        Assert.Multiple(() =>
        {
            Assert.That(written[0], Is.EqualTo(ACCEPTED_ROW.Trim().Replace("DIGEST", ProofDocumentSamples.Digest("numina-04217 export"), StringComparison.Ordinal)));
            Assert.That(written[1], Is.EqualTo(REFUSED_ROW.Trim()));
        });
    }

    [Test]
    public void TheSampleRunsDocumentsAreTakenByTheirSchemasAndAgreeTest()
    {
        var run = ProofDocumentRun.Check(ProofDocumentSamples.CheckRows(), ProofDocumentSamples.CheckProvenance(), ProofDocumentSamples.CheckLedger(),
            ProofDocumentSamples.CheckOptions(), ProofDocumentSamples.CheckProfile());
        var results = ProofDocumentRun.Schema(ProofDocumentWords.RESULTS);

        Assert.Multiple(() =>
        {
            foreach (var (row, index) in run.Rows.Select((row, index) => (row, index)))
                Assert.That(results.IsValid(row), Is.True, $"row {index}");

            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.REPORT).IsValid(ProofDocumentRun.Parse(run.Report)), Is.True, "the report");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.INTEGRITY).IsValid(ProofDocumentRun.Parse(run.Integrity)), Is.True, "the integrity");
            Assert.That(ProofDocumentRun.Schema(ProofDocumentWords.PROVENANCE).IsValid(ProofDocumentRun.Parse(run.Provenance)), Is.True, "the provenance");
            Assert.That(run.Violations(), Is.Empty, "the documents agree");
        });
    }

    #endregion

    #region Settlement Tests

    [TestCaseSource(nameof(Families))]
    public void EveryRowStateWritesARowTheSchemaTakesTest(string family)
    {
        var schema = ProofDocumentRun.Schema(ProofDocumentWords.RESULTS);
        var count = 0;

        Assert.Multiple(() =>
        {
            foreach (var state in ProofRowCombinations.Family(family))
            {
                var row = Row(state);
                var text = ProofDocumentRun.Text(stream => ProofResultsWriter.Write(stream, row, new ProofCheckTally()));
                var written = ProofDocumentRun.Parse(text);
                Assert.That(schema.IsValid(written), Is.True, $"{family} #{count}: {text}");
                Assert.That(ProofPresenceCheck.Unmet(written, ProofPresenceRules.Row(ProofRowSettlement.Settle(state)), row: true), Is.Empty, $"{family} #{count}");
                Assert.That(text, Does.EndWith("\n").And.Not.Contain("\n\n"), "one line a row");
                count++;
            }
        });

        Assert.That(count, Is.GreaterThan(0));
    }

    #endregion

    #region Refusal Tests

    [TestCase("index", "index is 3")]
    [TestCase("after a cut", "a row follows the one that cut the set")]
    [TestCase("id", "id is not")]
    [TestCase("no answer", "comes without the node's row")]
    [TestCase("another verdict", "the node's row says 'rejected'")]
    [TestCase("no digest", "export_sha256 of an accepted row")]
    [TestCase("error kind", "error_kind 'clever' is no class")]
    [TestCase("no refusal", "a refused row comes without its refusal")]
    [TestCase("another code", "the refusal says 'syntax_error'")]
    [TestCase("field", "field is not challenge, solution or empty")]
    public void ARowThatIsNotTheContractsIsRefusedBeforeAnythingIsWrittenTest(string broken, string problem)
    {
        var tally = new ProofCheckTally();
        var rows = ProofDocumentSamples.CheckRows();
        var row = rows[0];
        switch (broken)
        {
            case "index":
                row.Index = 3;
                break;
            case "after a cut":
                ProofResultsWriter.Write(Stream.Null, new ProofResultsRowData { Index = 0, State = new ProofRowStateData { Status = "refused", Code = "too_many_items" }, Refusal = new ProofRefusalData { Code = "too_many_items", Reason = "the set holds too many items" } }, tally);
                row.Index = 1;
                break;
            case "id":
                row.Id = "an id with blanks";
                break;
            case "no answer":
                row.Answer = null;
                break;
            case "another verdict":
                row.Answer!.Verdict = ProofResultWords.REJECTED;
                break;
            case "no digest":
                row.Answer!.ExportSha256 = "5c1e90ab";
                break;
            case "error kind":
                row.Answer!.ErrorKind = "clever";
                break;
            case "no refusal":
                row = rows[1];
                row.Index = 0;
                row.Refusal = null;
                break;
            case "another code":
                row = rows[1];
                row.Index = 0;
                row.Refusal!.Code = "syntax_error";
                break;
            case "field":
                row = rows[1];
                row.Index = 0;
                row.Refusal!.Field = "Challenge.lean";
                break;
        }

        var rowsBefore = tally.Rows;
        using var stream = new MemoryStream();

        Assert.Multiple(() =>
        {
            Assert.That(() => ProofResultsWriter.Write(stream, row, tally), Throws.TypeOf<ProofDocumentException>().With.Message.Contains(problem));
            Assert.That(stream.Length, Is.Zero, "nothing was written");
            Assert.That(tally.Rows, Is.EqualTo(rowsBefore), "nothing was counted");
        });
    }

    #endregion

    #region Message Tests

    [TestCase("/home/alice/items/Item.lean:3:4: unknown identifier 'x'")]
    [TestCase("could not read C:\\Users\\alice\\proof\\Item.olean")]
    [TestCase("could not read c:/Users/alice/proof/Item.olean")]
    [TestCase("loading file:///srv/proof/Item.olean failed")]
    [TestCase("from \\\\builder\\share\\Item.olean")]
    [TestCase("in \\\\?\\C:\\proof\\Item.olean")]
    [TestCase("object file '/opt/lean/lib/lean/Init.olean' does not exist")]
    public void AMessageThatNamesAPathIsWithheldTest(string message)
    {
        var row = ProofDocumentSamples.CheckRows()[2];
        row.Index = 0;
        row.Answer!.Error!.Message = message;

        var written = ProofDocumentRun.Parse(ProofDocumentRun.Text(stream => ProofResultsWriter.Write(stream, row, new ProofCheckTally())));

        Assert.Multiple(() =>
        {
            Assert.That(ProofDocumentText.HoldsAbsolutePath(message), Is.True);
            Assert.That(written.GetProperty("error").GetProperty("message").GetString(), Is.EqualTo(ProofSentences.MESSAGE_WITHHELD));
        });
    }

    [TestCase("<item>/Item.lean:3:4: unknown identifier 'x'")]
    [TestCase("<profile>/Mathlib/Order/Basic.olean is older than its source")]
    [TestCase("type mismatch: x / 2 has type Real")]
    [TestCase("see https://leanprover.github.io/theorem_proving_in_lean4/tactics.html")]
    [TestCase("1/2/3 is not a natural number")]
    [TestCase("Item.lean:3:4: linarith failed")]
    [TestCase("the goal (a / b) / c")]
    public void AMessageWithoutAPathIsKeptAsItIsTest(string message)
    {
        var row = ProofDocumentSamples.CheckRows()[2];
        row.Index = 0;
        row.Answer!.Error!.Message = message;

        var written = ProofDocumentRun.Parse(ProofDocumentRun.Text(stream => ProofResultsWriter.Write(stream, row, new ProofCheckTally())));

        Assert.That(written.GetProperty("error").GetProperty("message").GetString(), Is.EqualTo(message));
    }

    [Test]
    public void AMessageIsCutAt1024CharactersNeverInsideASurrogatePairTest()
    {
        var pair = char.ConvertFromUtf32(0x1D4D0);
        var even = new string('a', 1_022) + pair + "tail";
        var odd = new string('a', 1_023) + pair + "tail";

        Assert.Multiple(() =>
        {
            Assert.That(ProofDocumentText.Kept(even), Is.EqualTo(new string('a', 1_022) + pair), "the pair fits whole");
            Assert.That(ProofDocumentText.Kept(odd), Is.EqualTo(new string('a', 1_023)), "the pair that would be cut is left out whole");
            Assert.That(ProofDocumentText.Kept(new string('b', 5_000)), Has.Length.EqualTo(1_024));
            Assert.That(ProofDocumentText.Kept(null), Is.Empty);
        });
    }

    #endregion

    #region Tools

    /// <summary>The data of a row whose node answered as its settlement says.</summary>
    private static ProofResultsRowData Row(ProofRowStateData state)
    {
        var settled = ProofRowSettlement.Settle(state);
        var row = new ProofResultsRowData { Index = 0, Id = "item-0", State = state, Sample = state.Recheck is null ? "" : state.First?.Verdict == ProofResultWords.ACCEPTED ? ProofSample.RECHECK_ACCEPTED : ProofSample.RECHECK };
        if (settled.Status == ProofRunWords.OK)
        {
            var accepted = settled.Verdict == ProofResultWords.ACCEPTED;
            row.Answer = new ProofResultData
            {
                Verdict = settled.Verdict,
                Execution = settled.Execution,
                Path = settled.Path,
                Axioms = accepted ? ["Classical.choice", "Quot.sound", "propext"] : [],
                Heartbeats = 1_000,
                ExportSha256 = accepted ? ProofDocumentSamples.Digest("item-0 export") : null
            };

            if (settled.Verdict == ProofResultWords.REJECTED)
            {
                row.Answer.Error = new ProofErrorData { Line = 1, Column = 0, Message = "unsolved goals" };
                row.Answer.ErrorKind = ProofResultWords.UNSOLVED_GOALS;
                row.Answer.Errors = 1;
            }
        }

        if (settled.Status == ProofRunWords.REFUSED)
            row.Refusal = new ProofRefusalData { Code = settled.Code, Field = ProofDocumentWords.FIELD_CHALLENGE, Line = 1, Reason = "the challenge is refused" };

        return row;
    }

    #endregion
}
