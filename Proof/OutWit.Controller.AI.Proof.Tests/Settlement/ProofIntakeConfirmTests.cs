using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// The rows of exported challenges and of confirmations the server takes, and those it does not: each way one
/// can end as the node's code writes it, and each rule with the lie that breaks it alone.
/// </summary>
[TestFixture]
public sealed class ProofIntakeConfirmTests
{
    #region Constants

    /// <summary>The refusals that have to do with the two blobs alone, by name.</summary>
    private static readonly string[] RECORDS =
    [
        ProofResultWords.PACKAGE_MISMATCH, ProofResultWords.PACKAGE_HASH_MISMATCH, ProofResultWords.PACKAGE_UNREADABLE, ProofRunRefusals.EXPORT_SIZE_MISMATCH,
        ProofRunRefusals.EXPORT_DIGEST_MISMATCH, ProofResultWords.DOWNLOAD_FAILED
    ];

    /// <summary>The pre-check's codes, by name.</summary>
    private static readonly string[] PRECHECK =
    [
        ProofExportCodes.META_INVALID, ProofExportCodes.INDEX_INVALID, ProofExportCodes.ENTRY_DUPLICATE, ProofExportCodes.LINE_TOO_LONG, ProofExportCodes.LITERAL_TOO_LONG,
        ProofExportCodes.TERM_TOO_DEEP, ProofExportCodes.JSON_INVALID, ProofExportCodes.THEOREM_MISSING, ProofExportCodes.TOO_LARGE, ProofExportCodes.COMPRESSION_INVALID
    ];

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

    private static IEnumerable<TestCaseData> HonestChallenges()
    {
        yield return Challenge("exported", _ => { });
        yield return Challenge("elaborated, and its export could not be sent", _ => { }, what: "");
        yield return Challenge("it does not elaborate", _ => { }, ProofResultWords.CHALLENGE_ERROR);
        foreach (var execution in new[] { ProofResultWords.TIMEOUT, ProofResultWords.MEMORY_CAP, ProofResultWords.CRASHED, ProofResultWords.CANCELLED, ProofResultWords.UNAVAILABLE })
            yield return Challenge(execution, _ => { }, execution: execution);
    }

    private static IEnumerable<TestCaseData> ChallengeLies()
    {
        yield return Challenge("another ticket", row => row.Ticket = ProofTickets.New());
        yield return Challenge("another key", row => row.Key = ProofRunRows.Digest("another"));
        yield return Challenge("the export key of another policy", row => row.ExportKey = ProofConfirmPolicy.Of(["propext"], false).ChallengeExportKey(row.Key));
        yield return Challenge("another index", row => row.Index = 9);
        yield return Challenge("a verdict of an item", row => row.Verdict = ProofResultWords.REJECTED, what: "");
        yield return Challenge("an export beside a challenge that does not elaborate", row => row.Export = ProofRunRows.Export("a"), ProofResultWords.CHALLENGE_ERROR);
        yield return Challenge("no error where it does not elaborate", row => row.Errors = 0, ProofResultWords.CHALLENGE_ERROR);
        yield return Challenge("an error where it does", row => row.Errors = 1);
        yield return Challenge("a message where it does", row => row.Message = "well done");
        yield return Challenge("an export of no blob", row => row.Export!.BlobId = Guid.Empty);
        yield return Challenge("an export of a program that timed out", row => row.Execution = ProofResultWords.TIMEOUT);
        yield return Challenge("an execution no list has", row => row.Execution = "finished", execution: ProofResultWords.TIMEOUT);
        yield return Challenge("an execution of no program", row => row.Execution = ProofResultWords.NONE, execution: ProofResultWords.TIMEOUT);
        yield return Challenge("a time that is no number", row => row.Seconds = double.NaN);
        yield return Challenge("memory below 0", row => row.PeakBytes = -1);
        yield return Challenge("a message with a path", row => row.Message = "no file /home/somebody/a.lean", ProofResultWords.CHALLENGE_ERROR);
        yield return Challenge("a message that is null", row => row.Message = null!, ProofResultWords.CHALLENGE_ERROR);
    }

    private static IEnumerable<TestCaseData> HonestConfirmations()
    {
        yield return Confirm("confirmed", _ => { });
        foreach (var code in ProofRunWords.CONFIRMATION_CODES)
            yield return Confirm(code, _ => { }, code);

        foreach (var execution in new[] { ProofResultWords.UNSUPPORTED, ProofResultWords.TIMEOUT, ProofResultWords.MEMORY_CAP, ProofResultWords.CRASHED, ProofResultWords.CANCELLED })
            yield return Confirm(execution, _ => { }, execution: execution);

        foreach (var refusal in new[] { ProofResultWords.MEMORY_INSUFFICIENT, ProofResultWords.DOWNLOAD_FAILED, ProofResultWords.PACKAGE_HASH_MISMATCH, ProofRunRefusals.PRECHECK_CODES[0] })
            yield return Confirm(refusal, _ => { }, refusal: refusal);
    }

    /// <summary>
    /// Every refusal of a confirmation's input, by name, on its side: those that say nothing of the export (its blobs,
    /// or the machine), and those of the pre-check, which an honest checker's export never meets.
    /// </summary>
    private static IEnumerable<TestCaseData> Refusals()
    {
        foreach (var code in RECORDS.Append(ProofResultWords.MEMORY_INSUFFICIENT))
            yield return new TestCaseData(code, false).SetName($"{{m}}({code}, no answer)");

        foreach (var code in PRECHECK)
            yield return new TestCaseData(code, true).SetName($"{{m}}({code}, refused)");
    }

    private static IEnumerable<TestCaseData> ConfirmationLies()
    {
        yield return Confirm("another ticket", row => row.Ticket = ProofTickets.New());
        yield return Confirm("another key", row => row.Key = ProofRunRows.Digest("another"));
        yield return Confirm("another index", row => row.Index = 9);
        yield return Confirm("a result no list has", row => row.Result = "proved");
        yield return Confirm("confirmed with a code", row => row.Outcome = ProofRunWords.CONFIRMATION_CODES[0]);
        yield return Confirm("refused with no code", row => row.Result = ProofRunWords.REFUSED);
        yield return Confirm("refused with a code no list has", row => (row.Result, row.Outcome) = (ProofRunWords.REFUSED, "false"));
        yield return Confirm("about another item's export", row => row.SolutionSha256 = ProofRunRows.Digest("another"));
        yield return Confirm("about another challenge's export", row => row.ChallengeSha256 = ProofRunRows.Digest("another"));
        yield return Confirm("about no export", row => row.SolutionSha256 = "");
        yield return Confirm("an answer of a program that timed out", row => row.Execution = ProofResultWords.TIMEOUT);
        yield return Confirm("a result of a program that timed out", row => row.Result = ProofRunWords.CONFIRMED, execution: ProofResultWords.TIMEOUT);
        yield return Confirm("an execution no list has", row => row.Execution = "finished", execution: ProofResultWords.TIMEOUT);
        yield return Confirm("a result beside a refusal", row => row.Result = ProofRunWords.CONFIRMED, refusal: ProofResultWords.DOWNLOAD_FAILED);
        yield return Confirm("a refusal no list has", row => row.Refusal = "tired", refusal: ProofResultWords.DOWNLOAD_FAILED);
        yield return Confirm("a refusal that is null", row => row.Refusal = null!);
        yield return Confirm("a digest that is none", row => row.SolutionSha256 = "x", execution: ProofResultWords.TIMEOUT);
        yield return Confirm("a time below 0", row => row.Seconds = -1);
        yield return Confirm("a message of absurd length", row => row.Message = new string('m', 1 << 16));
    }

    #endregion

    #region Challenge Tests

    [TestCaseSource(nameof(HonestChallenges))]
    public async Task AChallengesRowAsTheNodeWritesItIsTakenTest(Func<string, object, object> row)
    {
        var (section, records) = await ChallengeAsync(row);

        Assert.That(section.Rejected, Is.Empty);
        Assert.That((records[0].Copies.Count, records[0].Key, records[0].Copies[0].Challenge!.Ticket, records[0].Copies[0].Challenge!.Key), Is.EqualTo((1, ProofRunRows.Digest("key"), "", "")));
    }

    [TestCaseSource(nameof(ChallengeLies))]
    public async Task AChallengesRowItCannotWriteIsNotTakenTest(Func<string, object, object> row)
    {
        var (section, records) = await ChallengeAsync(row);

        Assert.That((section.Rejected.Single().Name, records[0].Copies.Count), Is.EqualTo((ProofRunRefusals.CONTENT, 0)));
    }

    #endregion

    #region Confirmation Tests

    [TestCaseSource(nameof(HonestConfirmations))]
    public async Task AConfirmationsRowAsTheNodeWritesItIsTakenTest(Func<string, object, object> row)
    {
        var (section, records) = await ConfirmAsync(row);

        Assert.That(section.Rejected, Is.Empty);
        Assert.That((records[0].Copies.Count, records[0].Key, records[0].Copies[0].Confirm!.Ticket, records[0].Copies[0].Confirm!.SolutionSha256), Is.EqualTo((1, ProofRunRows.Digest("key"), "", "")));
        Assert.That((records[0].Asked!.Solution.Sha256, records[0].Asked!.Challenge.Sha256), Is.EqualTo((ProofRunRows.Digest("item"), ProofRunRows.Digest("challenge"))), "what was asked stands in the record");
    }

    [TestCaseSource(nameof(ConfirmationLies))]
    public async Task AConfirmationsRowItCannotWriteIsNotTakenTest(Func<string, object, object> row)
    {
        var (section, records) = await ConfirmAsync(row);

        Assert.That((section.Rejected.Single().Name, records[0].Copies.Count), Is.EqualTo((ProofRunRefusals.CONTENT, 0)));
    }

    #endregion

    #region Classification Tests

    [Test]
    public void EveryRefusalOfAConfirmationsInputIsOnOneSideTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofIntakeKindConfirm.RECORDS, Is.EquivalentTo(RECORDS), "what has to do with the two blobs alone");
            Assert.That(ProofIntakeKindConfirm.CONTRADICTIONS, Is.EquivalentTo(PRECHECK), "every code of the pre-check, and nothing else");
            Assert.That(ProofIntakeKindConfirm.CONTRADICTIONS, Is.EquivalentTo(ProofRunRefusals.PRECHECK_CODES));
            Assert.That(ProofIntakeKindConfirm.REFUSALS, Is.EquivalentTo(RECORDS.Append(ProofResultWords.MEMORY_INSUFFICIENT).Concat(PRECHECK)), "each refusal once, on one side");
            Assert.That(ProofRunWords.CONFIRMATION_CODES, Does.Contain(ProofIntakeKindConfirm.CONTRADICTED), "a word the documents have");
            Assert.That(ProofIntakeKindConfirm.CONTRADICTED, Is.EqualTo(ProofResultWords.STATEMENT_MISMATCH));
        });
    }

    /// <summary>
    /// A refusal is taken as the node writes it, whichever side it is on; one of the pre-check is the machine's answer,
    /// the export refused, and is counted as an answer of the fan-out, and the others are none.
    /// </summary>
    [TestCaseSource(nameof(Refusals))]
    public async Task ARefusalOfTheInputAnswersOnlyWhenThePrecheckRefusedTheExportTest(string refusal, bool answers)
    {
        var (section, records) = await ConfirmAsync((ticket, entry) => ProofRunRows.Confirm(ticket, (ProofConfirmEntryData)entry, refusal: refusal));
        var row = records[0].Copies.Single().Confirm!;

        Assert.Multiple(() =>
        {
            Assert.That(section.Rejected, Is.Empty);
            Assert.That((row.Refusal, row.Execution, row.Outcome, row.Result), Is.EqualTo((refusal, ProofResultWords.NONE, ProofResultWords.UNDETERMINED, "")), "the ledger keeps what the node wrote");
            Assert.That(ProofIntakeKindConfirm.AnswerOf(row), Is.EqualTo(answers ? ((string, string)?)(ProofRunWords.REFUSED, ProofResultWords.STATEMENT_MISMATCH) : null));
            Assert.That(section.Answered, Is.EqualTo(answers ? 1 : 0), "an answer of the fan-out");
            Assert.That(section.Failures, Is.Empty, "no program ran");
        });
    }

    #endregion

    #region Tools

    private async Task<(ProofLedgerSectionData Section, List<ProofLedgerRecordData> Records)> ChallengeAsync(Func<string, object, object> row)
    {
        var entry = new ProofChallengeEntryData { Index = 0, Key = ProofRunRows.Digest("key"), Challenge = "theorem t : 1 = 1 := by sorry" };
        var sent = await m_run.PackageAsync(ProofFanOut.CHALLENGES, [entry], challenge => challenge.Index);
        var answer = ProofRunRig.Bound(sent, await m_run.AnswerAsync(ProofPackageKind.ChallengeRows, sent.Ticket, [(ProofChallengeRowData)row(sent.Ticket, entry)]));
        return await m_run.IntakeAsync(ProofFanOut.CHALLENGES, [sent], [answer]);
    }

    private async Task<(ProofLedgerSectionData Section, List<ProofLedgerRecordData> Records)> ConfirmAsync(Func<string, object, object> row)
    {
        var entry = Entry();
        var sent = await m_run.PackageAsync(ProofFanOut.CONFIRMATIONS, [entry], confirmation => confirmation.Index);
        var answer = ProofRunRig.Bound(sent, await m_run.AnswerAsync(ProofPackageKind.ConfirmationRows, sent.Ticket, [(ProofConfirmRowData)row(sent.Ticket, entry)]));
        return await m_run.IntakeAsync(ProofFanOut.CONFIRMATIONS, [sent], [answer]);
    }

    private static ProofConfirmEntryData Entry()
    {
        return new ProofConfirmEntryData
        {
            Index = 0,
            Key = ProofRunRows.Digest("key"),
            ChallengeKey = ProofRunRows.Digest("challenge"),
            ChallengeExportKey = ProofRunRows.Digest("challenge export"),
            Theorem = "t",
            Solution = ProofRunRows.Export("item"),
            Challenge = ProofRunRows.Export("challenge")
        };
    }

    // The rows' types are internal, and a test's parameters are public.
    private static TestCaseData Challenge(string name, Action<ProofChallengeRowData> change, string verdict = ProofResultWords.ACCEPTED, string execution = ProofResultWords.COMPLETED, string? what = null)
    {
        Func<string, object, object> row = (ticket, entry) =>
        {
            var made = ProofRunRows.Challenge(ticket, (ProofChallengeEntryData)entry, verdict, execution, what);
            change(made);
            return made;
        };
        return new TestCaseData(row).SetName($"{{m}}({name})");
    }

    private static TestCaseData Confirm(string name, Action<ProofConfirmRowData> change, string outcome = ProofResultWords.ACCEPTED, string execution = ProofResultWords.COMPLETED, string refusal = "")
    {
        Func<string, object, object> row = (ticket, entry) =>
        {
            var made = ProofRunRows.Confirm(ticket, (ProofConfirmEntryData)entry, outcome, execution, refusal);
            change(made);
            return made;
        };
        return new TestCaseData(row).SetName($"{{m}}({name})");
    }

    #endregion
}
