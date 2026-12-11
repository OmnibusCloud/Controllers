using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// The documents of a run whose confirmations refused an acceptance's export at the pre-check, written from its ledger
/// as the activity writes them and held to their schemas and to each other: the three machines of the reviews settle
/// the row as the third opinions do, the acceptance they contradict is a lie, the row is among the disputes, and an
/// acceptance of theirs is not confirmed again. Every acceptance rests on one machine's word here, as it does at a
/// re-check rate of 0. The machines' answers are written short (<see cref="ProofRunScript"/>).
/// </summary>
[TestFixture]
public sealed class ProofSettleReviewsTests
{
    #region Fields

    private ProofRunRig? m_rig;

    private ProofRunDrive m_run = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_rig = new ProofRunRig(new ProofCheckOptionsData { RecheckRate = 0 });
        m_run = new ProofRunDrive(m_rig);
    }

    [TearDown]
    public void TearDown()
    {
        m_rig?.Dispose();
        m_rig = null;
    }

    #endregion

    #region Row Tests

    // The row, the lies, the dispute (cause, outcome, answers), the alarms.
    [TestCase("a0", "ok accepted one_copy/1 confirmed verified complete", 0, "", "", TestName = "{m}(an honest acceptance)")]
    [TestCase("a0; confirmations j j; reviews r r r", "ok rejected dispute/3 none none complete", 1, "precheck_differs resolved 4", "lies",
        TestName = "{m}(three that reject it settle it, and the acceptance is a lie)")]
    [TestCase("a0; confirmations j j; reviews i i r", "ok incomplete dispute/2 none none complete", 2, "precheck_differs resolved 4", "lies")]
    [TestCase("a0; confirmations y j; reconfirmations j j j; reviews r r r", "ok rejected dispute/3 none none complete", 2, "precheck_differs resolved 4", "lies",
        TestName = "{m}(the confirmer that confirmed it is a liar too)")]
    [TestCase("a0; confirmations j j; reviews a5 a5 a5", "ok accepted dispute/3 unavailable unverified partial", 1, "precheck_differs resolved 4", "lies machines_below_two",
        TestName = "{m}(a true item with another export: accepted by the three, and their export is not confirmed)")]
    [TestCase("a0; confirmations j j; reviews r i a5", "disputed:no_majority none dispute/0 none none disputed", 0, "precheck_differs no_majority 4", "disputed",
        TestName = "{m}(no majority: disputed, never accepted)")]
    [TestCase("a0; confirmations j j; reviews r t t", "disputed:too_few_copies none dispute/0 none none disputed", 0, "precheck_differs too_few_copies 2", "disputed",
        TestName = "{m}(too few answers that contradict it: disputed)")]
    [TestCase("a0; confirmations j j; reviews t t t", "ok accepted one_copy/1 refused:statement_mismatch unverified partial", 0, "precheck_differs too_few_copies 1",
        "accepted_confirmation_refused", TestName = "{m}(no answer at all: the acceptance stands, refused and unverified)")]
    [TestCase("a0; confirmations s s", "ok accepted one_copy/1 refused:statement_mismatch unverified partial", 0, "", "accepted_confirmation_refused",
        TestName = "{m}(the comparator's refusal leaves the acceptance as it is)")]
    public async Task AReviewedRowSaysWhatTheThreeSaidTest(string script, string expected, int lies, string dispute, string alarms)
    {
        var run = await PlayAsync(script);

        Assert.Multiple(() =>
        {
            Assert.That(run.Row(0), Is.EqualTo(expected));
            Assert.That(run.Summary("lies"), Is.EqualTo(lies));
            Assert.That(run.Summary("items_with_lies"), Is.EqualTo(Math.Min(lies, 1)), "the row's own answers hold a lie");
            Assert.That(run.Disputes, Is.EqualTo(dispute.Length == 0 ? Array.Empty<string>() : [$"0 {dispute}"]));
            Assert.That(run.Alarms, Is.EqualTo(alarms.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
        });
    }

    [Test]
    public async Task TheEighthFanOutIsARoundOfThreeInTheIntegrityDocumentTest()
    {
        var run = await PlayAsync("a0; confirmations j j; reviews r r r");
        var fanOuts = run.Integrity.GetProperty("fan_outs").EnumerateArray().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(fanOuts, Has.Count.EqualTo(ProofFanOut.ALL.Count));
            Assert.That(fanOuts[^1].GetProperty("round").GetString(), Is.EqualTo(ProofRunWords.DISPUTE));
            Assert.That(fanOuts[^1].GetProperty("packages").GetInt32(), Is.EqualTo(1));
            Assert.That(fanOuts[^1].GetProperty("copies").GetInt32(), Is.EqualTo(3));
            Assert.That(run.Counts("dispute_causes"), Is.EqualTo(new[] { $"{ProofRunWords.PRECHECK_DIFFERS} 1" }));
            Assert.That(run.Integrity.GetProperty("disputes")[0].GetProperty("before").GetString(), Is.EqualTo(ProofResultWords.ACCEPTED), "what it stood on before: one machine's acceptance");
        });
    }

    [Test]
    public async Task OnlyTheRefusedAcceptanceIsReviewedTest()
    {
        var run = await PlayAsync("a0; confirmations j j; reviews r r r", "a1", "r", "a3; confirmations s s");

        Assert.Multiple(() =>
        {
            Assert.That(run.Row(0), Is.EqualTo("ok rejected dispute/3 none none complete"));
            Assert.That(run.Row(1), Is.EqualTo("ok accepted one_copy/1 confirmed verified complete"));
            Assert.That(run.Row(2), Is.EqualTo("ok rejected one_copy/1 none none partial"));
            Assert.That(run.Row(3), Is.EqualTo("ok accepted one_copy/1 refused:statement_mismatch unverified partial"));
            Assert.That(run.Alarms, Is.EqualTo(new[] { ProofRunWords.LIES, ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED }));
        });
    }

    #endregion

    #region Tools

    private async Task<ProofSettledRun> PlayAsync(params string[] lines)
    {
        var script = new ProofRunScript(lines);
        script.Play(m_run);
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(script.Items)));
        return await m_run.SettleAsync();
    }

    #endregion
}
