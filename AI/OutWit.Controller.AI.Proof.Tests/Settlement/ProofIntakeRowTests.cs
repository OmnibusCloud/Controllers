using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// The rows of items the server takes, and those it does not: every way an item can end as the node's code
/// writes it is taken, and each rule of a row has the lie that breaks it alone. One such row costs its package
/// the whole answer.
/// </summary>
[TestFixture]
public sealed class ProofIntakeRowTests
{
    #region Constants

    private static readonly string BACKSLASH = new((char)92, 1);

    #endregion

    #region Fields

    private ProofRunRig m_run = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_run = new ProofRunRig();
    }

    [TearDown]
    public void TearDown()
    {
        m_run.Dispose();
    }

    #endregion

    #region Sources

    private static IEnumerable<TestCaseData> Honest()
    {
        yield return Row("accepted", (ticket, item) => ProofRunRows.Check(ticket, item));
        yield return Row("accepted without an export", (ticket, item) => ProofRunRows.Check(ticket, item, what: ""));
        yield return Row("accepted on no axiom", (ticket, item) => ProofRunRows.Check(ticket, item, axioms: []));
        foreach (var verdict in new[] { ProofResultWords.REJECTED, ProofResultWords.BUDGET, ProofResultWords.CHALLENGE_ERROR, ProofResultWords.INCOMPLETE, ProofResultWords.AXIOMS_REFUSED, ProofResultWords.STATEMENT_MISMATCH })
            yield return Row(verdict, (ticket, item) => ProofRunRows.Check(ticket, item, verdict));

        foreach (var execution in new[] { ProofResultWords.TIMEOUT, ProofResultWords.MEMORY_CAP, ProofResultWords.CRASHED, ProofResultWords.CANCELLED, ProofResultWords.UNAVAILABLE })
            yield return Row(execution, (ticket, item) => ProofRunRows.Check(ticket, item, execution: execution));

        yield return Changed("a fresh process", row => row.Path = ProofResultWords.FRESH);
        yield return Changed("no heartbeats measured", row => row.Heartbeats = null);
        yield return Changed("heartbeats a little over the budget", row => row.Heartbeats = 200_400_000);
        yield return Changed("no time measured", row => row.Seconds = null);
        yield return Changed("rejected with no error kept", row => (row.Error, row.ErrorKind, row.Errors) = (null, "", 0), ProofResultWords.REJECTED);
        yield return Changed("the last line of the solution", row => row.Error!.Line = 3, ProofResultWords.REJECTED);
        yield return Changed("the last line of the challenge", row => row.Error!.Line = 2, ProofResultWords.CHALLENGE_ERROR);
        yield return Changed("a message of the greatest length", row => row.Error!.Message = new string('m', ProofResultWords.MAX_MESSAGE_CHARACTERS), ProofResultWords.REJECTED);
        yield return Changed("a profile that did not load", row => (row.Path, row.Seconds, row.Error, row.ErrorKind, row.Errors) =
            (ProofResultWords.POOL, 1, new ProofErrorData { Line = 1, Message = "unknown module prefix 'Mathlib'" }, ProofResultWords.OTHER, 1), execution: ProofResultWords.UNAVAILABLE);
    }

    private static IEnumerable<TestCaseData> Lies()
    {
        return Words().Concat(Exports()).Concat(Axioms()).Concat(Numbers()).Concat(Errors());
    }

    private static IEnumerable<TestCaseData> Words()
    {
        yield return Changed("another ticket", row => row.Ticket = ProofTickets.New());
        yield return Changed("no ticket", row => row.Ticket = null!);
        yield return Changed("another id", row => row.Id = "item-1");
        yield return Changed("another index", row => row.Index = 7);
        yield return Changed("the other item's index", row => row.Index = 1);
        yield return Changed("a status of nobody's", row => row.Status = ProofRunWords.NO_RESULT);
        yield return Changed("a code beside ok", row => row.Code = ProofRunRefusals.SANITIZER_CODES[0]);
        yield return Changed("a verdict no list has", row => row.Verdict = "proved");
        yield return Changed("no verdict", row => row.Verdict = null!);
        yield return Changed("an execution no list has", row => row.Execution = "finished");
        yield return Changed("an execution of a program that never ran", row => row.Execution = ProofResultWords.NONE);
        yield return Changed("a path no list has", row => row.Path = "both");
        yield return Changed("a verdict of no path", row => row.Path = ProofResultWords.NONE);
        yield return Changed("a verdict of a program that timed out", row => row.Execution = ProofResultWords.TIMEOUT);
        yield return Changed("undetermined of a program that completed", row => row.Verdict = ProofResultWords.UNDETERMINED, ProofResultWords.REJECTED);
        yield return Changed("no process where one timed out", row => row.Path = ProofResultWords.NONE, execution: ProofResultWords.TIMEOUT);
        yield return Changed("a refusal of no code", row => Refuse(row, "because"));
        yield return Changed("a refusal with a verdict", row =>
        {
            Refuse(row, ProofRunRefusals.SANITIZER_CODES[0]);
            row.Verdict = ProofResultWords.REJECTED;
        });
    }

    private static IEnumerable<TestCaseData> Exports()
    {
        yield return Export("an export beside an item that is not accepted", row => (row.Row.Verdict, row.Row.Axioms) = (ProofResultWords.STATEMENT_MISMATCH, []));
        yield return Export("an export the row does not state", row => row.Row.ExportSha256 = null);
        yield return Export("an export of another digest than the row states", row => row.Row.ExportSha256 = ProofRunRows.Digest("another"));
        yield return Export("an export of another size than the row states", row => row.Row.ExportBytes++);
        yield return Export("an export the row states and does not have", row => row.Export = null);
        yield return Export("an export of no blob", row => row.Export!.BlobId = Guid.Empty);
        yield return Export("an export of no digest", row => row.Export!.Sha256 = row.Row.ExportSha256 = "none");
        yield return Export("an export in capitals", row => row.Export!.Sha256 = row.Row.ExportSha256 = row.Export.Sha256.ToUpperInvariant());
        yield return Export("an export whose blob has no digest", row => row.Export!.BlobSha256 = "");
        yield return Export("an export of no bytes", row => row.Row.ExportBytes = row.Export!.Bytes = 0);
        yield return Export("an export of absurd size", row => row.Row.ExportBytes = row.Export!.Bytes = long.MaxValue);
        yield return Export("a blob of absurd size", row => row.Export!.BlobBytes = long.MaxValue);
    }

    private static IEnumerable<TestCaseData> Axioms()
    {
        yield return Changed("axioms not in order", row => row.Axioms.Reverse());
        yield return Changed("an axiom twice", row => row.Axioms.Add("propext"));
        yield return Changed("an axiom the run does not permit", row => row.Axioms.Insert(2, "my.axiom"));
        yield return Changed("accepted on sorry", row => row.Axioms.Add(ProofAxioms.SORRY));
        yield return Changed("a native evaluation the run does not allow", row => row.Axioms = ["Lean.ofReduceBool"]);
        yield return Changed("no list of axioms", row => row.Axioms = null!);
        yield return Changed("an axiom that is null", row => row.Axioms = [null!]);
        yield return Changed("an axiom of no name", row => row.Axioms = [""], ProofResultWords.AXIOMS_REFUSED);
        yield return Changed("an axiom that is a path", row => row.Axioms = ["/home/somebody/lean"], ProofResultWords.AXIOMS_REFUSED);
        yield return Changed("an axiom of absurd length", row => row.Axioms = [new string('a', 2_000)], ProofResultWords.AXIOMS_REFUSED);
        yield return Changed("axioms of absurd number", row => row.Axioms = [.. Enumerable.Range(0, 2_000).Select(at => $"a{at:D4}")], ProofResultWords.AXIOMS_REFUSED);
        yield return Changed("refused axioms that are permitted", row => row.Axioms = ["propext"], ProofResultWords.AXIOMS_REFUSED);
        yield return Changed("incomplete without sorry", row => row.Axioms = ["propext"], ProofResultWords.INCOMPLETE);
        yield return Changed("another statement on an axiom that is refused", row => row.Axioms = ["my.axiom"], ProofResultWords.STATEMENT_MISMATCH);
        yield return Changed("axioms of a program that did not end", row => row.Axioms = ["propext"], execution: ProofResultWords.TIMEOUT);
    }

    private static IEnumerable<TestCaseData> Numbers()
    {
        yield return Changed("heartbeats below 0", row => row.Heartbeats = -1);
        yield return Changed("heartbeats of no count", row => row.Heartbeats = long.MaxValue);
        yield return Changed("heartbeats of a program that did not end", row => row.Heartbeats = 1, execution: ProofResultWords.TIMEOUT);
        yield return Changed("a time below 0", row => row.Seconds = -1);
        yield return Changed("a time that is no number", row => row.Seconds = double.NaN);
        yield return Changed("a time without an end", row => row.Seconds = double.PositiveInfinity);
    }

    private static IEnumerable<TestCaseData> Errors()
    {
        yield return Changed("accepted with an error", row => row.Errors = 1);
        yield return Changed("accepted with the class of an error", row => row.ErrorKind = ProofResultWords.OTHER);
        yield return Changed("errors below 0", row => row.Errors = -1, ProofResultWords.REJECTED);
        yield return Changed("an error that is not counted", row => row.Errors = 0, ProofResultWords.REJECTED);
        yield return Changed("a budget that no error says", row => (row.Error, row.ErrorKind, row.Errors) = (null, "", 0), ProofResultWords.BUDGET);
        yield return Changed("an error of no class", row => row.ErrorKind = "", ProofResultWords.REJECTED);
        yield return Changed("a class no list has", row => row.ErrorKind = "bad", ProofResultWords.REJECTED);
        yield return Changed("a class that is null", row => row.ErrorKind = null!, ProofResultWords.REJECTED);
        yield return Changed("an error on line 0", row => row.Error!.Line = 0, ProofResultWords.REJECTED);
        yield return Changed("an error behind the solution", row => row.Error!.Line = 4, ProofResultWords.REJECTED);
        yield return Changed("an error behind the challenge", row => row.Error!.Line = 3, ProofResultWords.CHALLENGE_ERROR);
        yield return Changed("an error before its line", row => row.Error!.Column = -1, ProofResultWords.REJECTED);
        yield return Changed("an error that says nothing", row => row.Error!.Message = "", ProofResultWords.REJECTED);
        yield return Changed("an error whose message is null", row => row.Error!.Message = null!, ProofResultWords.REJECTED);
        yield return Changed("a message that is too long", row => row.Error!.Message = new string('m', ProofResultWords.MAX_MESSAGE_CHARACTERS + 1), ProofResultWords.REJECTED);
        yield return Changed("a message with a path of Windows", row => row.Error!.Message = $"no file C:{BACKSLASH}Users{BACKSLASH}somebody{BACKSLASH}a.lean", ProofResultWords.REJECTED);
        yield return Changed("a message with a path of Linux", row => row.Error!.Message = "no file /home/somebody/a.lean", ProofResultWords.REJECTED);
        yield return Changed("an error of a program that did not end", row => (row.Error, row.ErrorKind, row.Errors) = (new ProofErrorData { Line = 1, Message = "m" }, ProofResultWords.OTHER, 1),
            execution: ProofResultWords.TIMEOUT);
    }

    #endregion

    #region Row Tests

    [TestCaseSource(nameof(Honest))]
    public async Task WhatTheNodesCodeWritesIsTakenTest(Func<string, ProofItemData, object> row)
    {
        var (section, records) = await TakeAsync(m_run, row);

        Assert.That(section.Rejected, Is.Empty);
        Assert.That(records.Select(record => record.Copies.Count), Is.EqualTo(new[] { 1, 1 }));
    }

    [TestCaseSource(nameof(Lies))]
    public async Task WhatItCannotWriteCostsThePackageItsAnswerTest(Func<string, ProofItemData, object> row)
    {
        var (section, records) = await TakeAsync(m_run, row);

        Assert.That(section.Rejected.Select(count => (count.Name, count.Count)), Is.EqualTo(new[] { (ProofRunRefusals.CONTENT, 1) }));
        Assert.That(records.Select(record => (record.Copies.Count, record.Fate)), Is.All.EqualTo((0, ProofRunRefusals.CONTENT)));
    }

    [Test]
    public async Task ANativeEvaluationIsTakenWhereTheRunAllowsItTest()
    {
        using var run = new ProofRunRig(new ProofCheckOptionsData { AllowNative = true });
        Func<string, ProofItemData, object> native = (ticket, item) => ProofRunRows.Check(ticket, item, axioms: ["Lean.ofReduceBool", "item.one._native.native_decide.ax_1", "propext"]);

        Assert.That((await TakeAsync(run, native)).Section.Answered, Is.EqualTo(2));
        Assert.That((await TakeAsync(m_run, native)).Section.Answered, Is.Zero, "not where it does not");
        Assert.That((await TakeAsync(run, (ticket, item) => ProofRunRows.Check(ticket, item, axioms: ["my.axiom"]))).Section.Answered, Is.Zero, "another axiom stays refused");
    }

    [Test]
    public async Task AnItemTheNodesReaderRefusedHasNoAnswerAndItsWordTest()
    {
        var (section, records) = await TakeAsync(m_run, (ticket, item) =>
        {
            var row = ProofRunRows.Check(ticket, item, what: "");
            Refuse(row.Row, ProofRunRefusals.SANITIZER_CODES[0]);
            return row;
        });

        Assert.That((section.Rejected.Count, section.Answered, records[0].Copies[0].Check!.Row.Status), Is.EqualTo((0, 1, ProofRunWords.REFUSED)));
    }

    #endregion

    #region Tools

    /// <summary>A package of two items of which the first has the row; the answer is taken in.</summary>
    private static async Task<(ProofLedgerSectionData Section, List<ProofLedgerRecordData> Records)> TakeAsync(ProofRunRig run, Func<string, ProofItemData, object> row)
    {
        var items = ProofNodeRig.Items(2);
        items[0].Challenge = "theorem t0 :\n    0 + 1 = 1 + 0 := by sorry";
        items[0].Solution = "by\n  skip\n  norm_num";

        var sent = await run.PackageAsync(items);
        var answer = await run.CheckAsync(sent, item => item.Index == 0 ? (ProofCheckRowData)row(sent.Ticket, item) : ProofRunRows.Check(sent.Ticket, item));
        return await run.IntakeAsync(ProofFanOut.ITEMS, [sent], [answer]);
    }

    // The row's type is internal, and a test's parameters are public.
    private static TestCaseData Row(string name, Func<string, ProofItemData, object> row)
    {
        return new TestCaseData(row).SetName($"{{m}}({name})");
    }

    private static TestCaseData Changed(string name, Action<ProofResultData> change, string verdict = ProofResultWords.ACCEPTED, string execution = ProofResultWords.COMPLETED)
    {
        return Row(name, (ticket, item) =>
        {
            var row = ProofRunRows.Check(ticket, item, verdict, execution, what: "");
            change(row.Row);
            return row;
        });
    }

    private static TestCaseData Export(string name, Action<ProofCheckRowData> change)
    {
        return Row(name, (ticket, item) =>
        {
            var row = ProofRunRows.Check(ticket, item);
            change(row);
            return row;
        });
    }

    private static void Refuse(ProofResultData row, string code)
    {
        (row.Status, row.Code, row.Verdict, row.Execution, row.Path) = (ProofRunWords.REFUSED, code, ProofResultWords.NONE, ProofResultWords.NONE, ProofResultWords.NONE);
        (row.Axioms, row.Heartbeats, row.Seconds) = ([], null, null);
    }

    #endregion
}
