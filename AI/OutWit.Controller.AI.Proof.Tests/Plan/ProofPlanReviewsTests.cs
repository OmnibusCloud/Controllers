using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// What the last fan-out, the reviews, sends, made of the ledger and the set as the activity makes it: the accepted items whose
/// export two machines refused at the pre-check of its confirmation, and nothing else. Nothing is checked again by
/// chance here, so every acceptance rests on one machine's word, as it does at a re-check rate of 0. The machines'
/// answers are written short (<see cref="ProofRunScript"/>).
/// </summary>
[TestFixture]
public sealed class ProofPlanReviewsTests
{
    #region Fields

    private ProofRunRig? m_rig;

    private ProofRunDrive m_run = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        Use(new ProofCheckOptionsData { RecheckRate = 0 });
    }

    [TearDown]
    public void TearDown()
    {
        m_rig?.Dispose();
        m_rig = null;
    }

    #endregion

    #region Plan Tests

    // The items, separated by bars: the items reviewed.
    [TestCase("a0 | a1 | r", "", TestName = "{m}(an honest run sends nothing)")]
    [TestCase("a0; confirmations j j | a1", "0")]
    [TestCase("a0; confirmations j j | r | a2; confirmations j j | a3", "0 2")]
    [TestCase("t; repairs a0 a0; confirmations j j", "0", TestName = "{m}(an acceptance of the repairs as well)")]
    [TestCase("a0; confirmations y j; reconfirmations j j j", "0", TestName = "{m}(two refusals of the three settle it)")]
    [TestCase("a0; confirmations j t; reconfirmations j j t", "0")]
    [TestCase("a0; confirmations j w; reconfirmations j j j", "0")]
    [TestCase("a0; confirmations s s", "", TestName = "{m}(the comparator's refusal can be the item's own matter: nothing is sent)")]
    [TestCase("a0; confirmations k k", "")]
    [TestCase("a0; confirmations x x", "")]
    [TestCase("a0; confirmations j s", "", TestName = "{m}(one machine's pre-check is not two)")]
    [TestCase("a0; confirmations y j; reconfirmations y y j", "", TestName = "{m}(nor a confirmation that settled otherwise)")]
    [TestCase("a0; confirmations y j; reconfirmations y j t", "", TestName = "{m}(nor one that did not settle)")]
    [TestCase("a0; confirmations j t; reconfirmations t t t", "")]
    public async Task TheReviewsAreTheAcceptancesTwoMachinesRefusedAtThePrecheckTest(string lines, string reviewed)
    {
        await PlayAsync(lines);

        Assert.That(string.Join(' ', m_run.ItemsOf(ProofFanOut.REVIEWS)), Is.EqualTo(reviewed));
        Assert.That(m_run.Sent[ProofFanOut.REVIEWS], Has.Count.EqualTo(reviewed.Length == 0 ? 0 : 1), "nothing to send is no package");
    }

    [Test]
    public async Task TheReviewsAreAskedOfThreeMachinesAsTheThirdOpinionsAreTest()
    {
        await PlayAsync("a0; confirmations j j", "a1; confirmations j j");

        Assert.Multiple(() =>
        {
            Assert.That(m_run.Sections[ProofFanOut.REVIEWS].Entries, Is.EqualTo(2));
            Assert.That(m_run.Sections[ProofFanOut.REVIEWS].Rows, Is.EqualTo(2 * ProofFanOut.REVIEWS.Copies), "every item on three machines");
            Assert.That((ProofFanOut.REVIEWS.Round, ProofFanOut.REVIEWS.Copies, ProofFanOut.REVIEWS.Entries), Is.EqualTo((ProofFanOut.DISPUTES.Round, ProofFanOut.DISPUTES.Copies, ProofFanOut.DISPUTES.Entries)));
            Assert.That(ProofFanOut.ALL[^1], Is.SameAs(ProofFanOut.REVIEWS), "the last fan-out, after the confirmations");
            Assert.That(ProofFanOut.REVIEWS.KeepsSurplus, Is.False, "no round follows it");
        });
    }

    [Test]
    public async Task ASampleOfTheConfirmationsSendsNoReviewTest()
    {
        Use(new ProofCheckOptionsData { RecheckRate = 0, Confirm = ProofConfirm.Sample, ConfirmRate = 1 });
        await PlayAsync("a0; confirmations j j");

        Assert.Multiple(() =>
        {
            Assert.That(m_run.Sections[ProofFanOut.CONFIRMATIONS].Entries, Is.EqualTo(1), "it was confirmed");
            Assert.That(m_run.ItemsOf(ProofFanOut.REVIEWS), Is.Empty, "the documents hold the sample to the rows as they stand");
        });
    }

    #endregion

    #region Tools

    private void Use(ProofCheckOptionsData options)
    {
        m_rig?.Dispose();
        m_rig = new ProofRunRig(options);
        m_run = new ProofRunDrive(m_rig);
    }

    private async Task PlayAsync(params string[] lines)
    {
        var script = new ProofRunScript(lines.Length == 1 ? lines[0].Split('|', StringSplitOptions.TrimEntries) : lines);
        script.Play(m_run);
        await m_run.RunAsync(await m_run.SetAsync(ProofRunDrive.Lines(script.Items)));
    }

    #endregion
}
