using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// What follows from the answers a run has of an item, case by case beside the one that must go the other way: what
/// is sent next and why, what the row settles to once everything is in, which answers are lies, and which exports a
/// confirmation can be asked with. The answers are written short (<see cref="ProofRunRecords"/>).
/// </summary>
[TestFixture]
public sealed class ProofRowRulingTests
{
    #region Next Tests

    // The first fan-out: one machine.
    [TestCase("r", null, null, "sample", TestName = "{m}(a rejected item of one machine can be looked at again)")]
    [TestCase("i", null, null, "sample")]
    [TestCase("x", null, null, "sample")]
    [TestCase("s", null, null, "sample")]
    [TestCase("c", null, null, "sample")]
    [TestCase("b", null, null, "sample")]
    [TestCase("a1", null, null, "sample", TestName = "{m}(an accepted one is for the sample of the accepted)")]
    [TestCase("a-", null, null, "sample")]
    [TestCase("t", null, null, "repair", TestName = "{m}(a program that did not complete is no answer)")]
    [TestCase("u", null, null, "repair")]
    [TestCase("f", null, null, "repair")]
    [TestCase("!no_answer", null, null, "repair")]
    [TestCase("!disk_insufficient", null, null, "repair")]
    [TestCase("r r +", null, null, "surplus")]
    // The repairs: two machines.
    [TestCase("t", "r r", null, "settled", TestName = "{m}(two equal answers of the repairs are two machines)")]
    [TestCase("t", "a1 a1", null, "settled")]
    [TestCase("t", "a1? a1?", null, "sample")]
    [TestCase("t", "r? r?", null, "sample", TestName = "{m}(and one when the platform did not say the packages)")]
    [TestCase("t", "r i", null, "outcomes_differ")]
    [TestCase("t", "b r", null, "outcomes_differ", TestName = "{m}(either side of the budget is no answer two machines share)")]
    [TestCase("t", "i I", null, "audit_differs")]
    [TestCase("t", "a1 a2", null, "digests_differ")]
    [TestCase("t", "a1 a-", null, "digests_differ")]
    [TestCase("t", "r", null, "copies_short")]
    [TestCase("t", "r t", null, "copies_short")]
    [TestCase("t", "t t", null, "nothing", TestName = "{m}(no answer of the repairs either ends it)")]
    [TestCase("t", "", null, "nothing")]
    [TestCase("t", "r r r +", null, "surplus")]
    // The re-checks: two machines, against the first answer.
    [TestCase("r", null, "r r", "settled")]
    [TestCase("r", null, "i i", "settled", TestName = "{m}(two machines settle another verdict)")]
    [TestCase("r", null, "a1 a1", "outcomes_differ", TestName = "{m}(but no acceptance the first answer was none of)")]
    [TestCase("b", null, "r r", "settled")]
    [TestCase("b", null, "a1 a1", "outcomes_differ")]
    [TestCase("r", null, "r i", "outcomes_differ")]
    [TestCase("r", null, "i", "outcomes_differ")]
    [TestCase("i", null, "I i", "audit_differs")]
    [TestCase("r", null, "r", "copies_short")]
    [TestCase("r", null, "r t", "copies_short")]
    [TestCase("r", null, "", "copies_short")]
    [TestCase("r", null, "r? r?", "settled", TestName = "{m}(equal answers without a package are not asked for again)")]
    [TestCase("r", null, "i? i?", "outcomes_differ")]
    [TestCase("r", null, "r r r +", "surplus")]
    [TestCase("t", "r? r?", "r r", "settled")]
    // An accepted first answer, which the sample of the accepted re-checks.
    [TestCase("a1", null, "a1 a1", "settled")]
    [TestCase("a1", null, "r r", "outcomes_differ", TestName = "{m}(nor a first acceptance two machines do not repeat)")]
    [TestCase("a1", null, "b b", "outcomes_differ")]
    [TestCase("a1", null, "a2 a2", "digests_differ", TestName = "{m}(nor one whose export two machines do not repeat)")]
    [TestCase("a1", null, "a- a-", "settled", TestName = "{m}(an export they could not make says nothing against it)")]
    [TestCase("a-", null, "a1 a1", "settled")]
    [TestCase("a1", null, "a1", "copies_short")]
    [TestCase("a1", null, "a1? a1?", "settled")]
    public void WhatGoesOutNextFollowsFromTheAnswersTest(string items, string? repair, string? recheck, string next)
    {
        var ruling = Ruling(items, repair, recheck, null);
        var found = ruling.NeedsRepair && repair == null ? "repair"
            : ruling.Cause ?? (recheck == null && (ruling.IsEligible || ruling.IsEligibleAccepted) ? "sample" : ruling.First.Answers.Count > 0 ? "settled" : "nothing");

        Assert.That(found, Is.EqualTo(next));
        if (recheck != null)
            Assert.That(ruling.IsEligible || ruling.IsEligibleAccepted, Is.True, "a row stays one a sample could choose");
    }

    [TestCase("a1", "r r", true)]
    [TestCase("r", "a1 a1", true)]
    [TestCase("r", "i i", true)]
    [TestCase("a1", "a2 a2", true)]
    [TestCase("b", "r r", false, TestName = "{m}(either side of the budget is no lie)")]
    [TestCase("a1", "b b", false)]
    [TestCase("a1", "a1 a1", false)]
    [TestCase("a1", "a- a-", false)]
    [TestCase("r", "r i", false, TestName = "{m}(two machines that differ find nothing)")]
    [TestCase("r", "i? i?", false, TestName = "{m}(nor do answers without a package)")]
    [TestCase("r", "i", false)]
    [TestCase("r", "i i i +", false)]
    public void AReCheckFindsALieWhereTwoMachinesContradictTheFirstAnswerTest(string items, string recheck, bool lie)
    {
        Assert.That(Ruling(items, null, recheck, null).RecheckFoundLie, Is.EqualTo(lie));
    }

    [TestCase("r", null, null, "lie_in_package")]
    [TestCase("a1", null, null, "lie_in_package", TestName = "{m}(an acceptance as well)")]
    [TestCase("a-", null, null, "lie_in_package")]
    [TestCase("r", null, "r r", "settled", TestName = "{m}(not a row its own re-check settled)")]
    [TestCase("a1", null, "a1 a1", "settled")]
    [TestCase("r", null, "a1 a1", "outcomes_differ", TestName = "{m}(nor one its own re-check sends)")]
    [TestCase("t", null, null, "repair", TestName = "{m}(nor one without an answer)")]
    [TestCase("t", "r? r?", null, "sample", TestName = "{m}(nor one the repairs answered: it is of no package of the first fan-out)")]
    [TestCase("r r +", null, null, "surplus")]
    public void TheRowsOfAPackageInWhichAReCheckFoundALieGoToThreeTest(string items, string? repair, string? recheck, string next)
    {
        var ruling = ProofRowRuling.Of(ProofRunRecords.Item(items)!, ProofRunRecords.Item(repair), ProofRunRecords.Item(recheck), null, packageLied: true);
        var found = ruling.NeedsRepair && repair == null ? "repair"
            : ruling.Cause ?? (recheck == null && (ruling.IsEligible || ruling.IsEligibleAccepted) ? "sample" : "settled");

        Assert.Multiple(() =>
        {
            Assert.That(found, Is.EqualTo(next));
            Assert.That(Ruling(items, repair, recheck, null).Cause, Is.Not.EqualTo(ProofRunWords.LIE_IN_PACKAGE), "only a package a lie was found in");
        });
    }

    [TestCase("r", null, "rejected")]
    [TestCase("a1", null, "accepted")]
    [TestCase("t", "r r", "", TestName = "{m}(two machines' answer is no one machine's)")]
    [TestCase("t", "r? r?", "rejected")]
    [TestCase("t", "r i", "")]
    [TestCase("r r +", null, "")]
    [TestCase("t", null, "")]
    public void ARowSaysWhatItStoodOnBeforeTest(string items, string? repair, string before)
    {
        Assert.That(Ruling(items, repair, null, null).Before, Is.EqualTo(before));
    }

    [Test]
    public void EveryCauseIsAWordOfTheDocumentsTest()
    {
        foreach (var cause in new[] { "surplus", "outcomes_differ", "audit_differs", "digests_differ", "copies_short", "lie_in_package", "precheck_differs" })
            Assert.That(ProofRunWords.DISPUTE_CAUSES, Has.Member(cause));
    }

    #endregion

    #region Settlement Tests

    // items, repairs, re-check, third opinions: verdict (or the code of a row without one), settled by, copies, assurance before any confirmation, re-check, lies.
    [TestCase("r", null, null, null, "rejected one_copy 1 partial - 0")]
    [TestCase("t", "r r", null, null, "rejected copies 2 complete - 0")]
    [TestCase("t", "r? r?", null, null, "rejected one_copy 2 partial - 0")]
    [TestCase("r", null, "r r", null, "rejected copies 3 complete agree 0")]
    [TestCase("r", null, "r? r?", null, "rejected one_copy 3 partial agree 0")]
    [TestCase("r", null, "i i", null, "incomplete copies 2 complete disagree 1")]
    [TestCase("b", null, "r r", null, "rejected copies 2 complete disagree 0 flip")]
    [TestCase("r", null, "a1 a1", "a1 a1 a1", "accepted dispute 3 partial disagree 1")]
    [TestCase("r", null, "a1 a1", "r r r", "rejected dispute 3 complete disagree 2")]
    [TestCase("a1", null, "a1 a1", null, "accepted copies 3 partial agree 0")]
    [TestCase("a1", null, "a- a-", null, "accepted copies 3 partial agree 0", TestName = "{m}(an acceptance two machines repeat without its export rests on three)")]
    [TestCase("a-", null, "a1 a1", null, "accepted copies 3 partial agree 0", TestName = "{m}(and one they repeat with the export the first could not make)")]
    [TestCase("a1", null, "r r", "r r r", "rejected dispute 3 complete disagree 1")]
    [TestCase("a1", null, "r r", "a1 a1 a1", "accepted dispute 3 partial disagree 2")]
    [TestCase("a1", null, "a2 a2", "a2 a2 a2", "accepted dispute 3 partial disagree 1")]
    [TestCase("a1", null, "r r", "r t t", "too_few_copies dispute 0 disputed disputed 0")]
    [TestCase("r", null, "r i", "r r i", "rejected dispute 2 complete agree 2")]
    [TestCase("r", null, "r i", "i i r", "incomplete dispute 2 complete disagree 3")]
    [TestCase("r", null, "r i", "r i", "no_majority dispute 0 disputed disputed 0")]
    [TestCase("r", null, "r i", "r", "too_few_copies dispute 0 disputed disputed 0")]
    [TestCase("r", null, "r i", "r? r? r?", "surplus_copies dispute 0 disputed disputed 0")]
    [TestCase("r", null, "r", "r r", "rejected dispute 2 complete agree 0")]
    [TestCase("r", null, "r", "r", "rejected one_copy 3 partial agree 0")]
    [TestCase("r", null, "r", "", "rejected one_copy 2 partial agree 0")]
    [TestCase("r", null, "", "", "rejected one_copy 1 partial - 0")]
    [TestCase("r", null, "", "i", "too_few_copies dispute 0 disputed disputed 0")]
    [TestCase("r", null, "", "i i b", "incomplete dispute 2 complete disagree 1 flip")]
    [TestCase("t", "r", null, "r r r", "rejected dispute 3 complete - 0")]
    [TestCase("t", "r", null, "", "rejected one_copy 1 partial - 0")]
    [TestCase("t", "r", null, "r", "rejected one_copy 2 partial - 0")]
    [TestCase("t", "r", null, "i", "too_few_copies dispute 0 disputed - 0")]
    [TestCase("t", "r i", null, "r r i", "rejected dispute 2 complete - 2")]
    [TestCase("t", "r i", null, "", "too_few_copies dispute 0 disputed - 0")]
    [TestCase("t", "b r", null, "b r", "no_majority dispute 0 disputed - 0 flip")]
    [TestCase("t", "a1 a-", null, "a1 a1", "accepted dispute 2 partial - 0")]
    [TestCase("t", "a1 a-", null, "a-", "accepted one_copy 3 partial - 0")]
    [TestCase("t", "a1 a2", null, "a1 a1 a2", "accepted dispute 2 partial - 2")]
    [TestCase("t", "a1 a2", null, "a1 a2", "no_majority dispute 0 disputed - 0")]
    [TestCase("r r +", null, null, "r r r", "rejected dispute 3 complete - 0")]
    [TestCase("r r +", null, null, "", "rejected one_copy 2 partial - 0")]
    // No answer at all.
    [TestCase("t", "t m", null, null, "undetermined/timeout one_copy 1 partial - 0")]
    [TestCase("t", "m m", null, null, "undetermined/memory_cap one_copy 1 partial - 0")]
    [TestCase("t", "!no_answer", null, null, "undetermined/timeout one_copy 1 partial - 0")]
    [TestCase("t", "u u", null, null, "undetermined/timeout one_copy 1 partial - 0")]
    [TestCase("!no_answer", "!disk_insufficient", null, null, "disk_insufficient  0 partial - 0")]
    [TestCase("!disk_insufficient", "!no_answer", null, null, "no_answer  0 partial - 0")]
    [TestCase("u", "u u", null, null, "toolchain_unavailable  0 partial - 0")]
    [TestCase("f", "f f", null, null, "node_refused  0 partial - 0")]
    public void ARowSettlesFromItsAnswersTest(string items, string? repair, string? recheck, string? dispute, string expected)
    {
        var ruling = Ruling(items, repair, recheck, dispute);
        var settled = ProofRowSettlement.Settle(ruling.State());
        var verdict = settled.Status != ProofRunWords.OK ? settled.Code : settled.Execution == ProofResultWords.COMPLETED ? settled.Verdict : $"{settled.Verdict}/{settled.Execution}";

        Assert.That($"{verdict} {settled.SettledBy} {settled.Copies} {settled.Assurance} {settled.RecheckResult ?? "-"} {ruling.Lies(settled)}{(settled.Flip ? " flip" : "")}", Is.EqualTo(expected));
        Assert.That(ruling.Cause != null || dispute == null, Is.True, "three more machines are asked for a cause alone");
        Assert.That(ProofPresenceRules.Violations(settled), Is.Empty);

        // The row it is written from says what it settled to.
        var row = ruling.RowOf(settled)?.Row;
        Assert.That((row?.Verdict ?? "none", row?.Execution ?? "none"), Is.EqualTo((settled.Verdict, settled.Execution)));
    }

    [Test]
    public void TheBindingIsThatOfEveryAnswerTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Ruling("r", null, null, null).State().Binding, Is.EqualTo("bound"));
            Assert.That(Ruling("r", null, "r r?", null).State().Binding, Is.EqualTo("unbound"));
            Assert.That(Ruling("r?", null, null, null).State().Binding, Is.EqualTo("unbound"));
            Assert.That(Ruling("t?", "!no_answer", null, null).State().Binding, Is.EqualTo("unbound"), "of a program that did not complete too");
            Assert.That(Ruling("!no_answer", "", null, null).State().Binding, Is.Empty, "no answer is bound to nothing");
        });
    }

    #endregion

    #region Review Tests

    // items, re-check, third opinions, reviews: as above, and the review settles the row whatever came before it.
    [TestCase("a1", null, null, "r r r", "rejected dispute 3 complete - 1", TestName = "{m}(three that reject an acceptance settle it, and the acceptance is a lie)")]
    [TestCase("a1", null, null, "i i r", "incomplete dispute 2 complete - 2")]
    [TestCase("a1", null, null, "a2 a2 a2", "accepted dispute 3 partial - 1", TestName = "{m}(a true item with another export: the three's export, and the first is a lie)")]
    [TestCase("a1", null, null, "a1 a1 a1", "accepted dispute 3 partial - 0", TestName = "{m}(three that repeat the refused export are believed)")]
    [TestCase("a1", null, null, "r i a2", "no_majority dispute 0 disputed - 0", TestName = "{m}(no majority: disputed, never accepted)")]
    [TestCase("a1", null, null, "r i", "no_majority dispute 0 disputed - 0")]
    [TestCase("a1", null, null, "r t t", "too_few_copies dispute 0 disputed - 0", TestName = "{m}(too few answers that contradict it: disputed)")]
    [TestCase("a1", null, null, "a1 t t", "accepted one_copy 2 partial - 0", TestName = "{m}(too few that do not: it keeps its answer)")]
    [TestCase("a1", null, null, "t t t", "accepted one_copy 1 partial - 0", TestName = "{m}(none at all: it keeps its answer)")]
    [TestCase("a1", "a1 a1", null, "r r r", "rejected dispute 3 complete disagree 3", TestName = "{m}(over a re-check that repeated it)")]
    [TestCase("a1", "r r", "a1 a1 a1", "r r r", "rejected dispute 3 complete disagree 4", TestName = "{m}(and over three before it)")]
    public void AnAcceptanceTheConfirmationsRefusedAtThePrecheckIsSettledByTheReviewTest(string items, string? recheck, string? dispute, string review, string expected)
    {
        var ruling = ProofRowRuling.Of(ProofRunRecords.Item(items)!, null, ProofRunRecords.Item(recheck), ProofRunRecords.Item(dispute), review: ProofRunRecords.Item(review));
        var settled = ProofRowSettlement.Settle(ruling.State());
        var verdict = settled.Status != ProofRunWords.OK ? settled.Code : settled.Verdict;

        Assert.Multiple(() =>
        {
            Assert.That($"{verdict} {settled.SettledBy} {settled.Copies} {settled.Assurance} {settled.RecheckResult ?? "-"} {ruling.Lies(settled)}", Is.EqualTo(expected));
            Assert.That(ruling.Cause, Is.EqualTo(ProofRunWords.PRECHECK_DIFFERS));
            Assert.That(ruling.Last, Is.SameAs(ruling.Review), "the last round of three is the review");
            Assert.That(ProofPresenceRules.Violations(settled), Is.Empty);

            var row = ruling.RowOf(settled)?.Row;
            Assert.That((row?.Verdict ?? "none", row?.Execution ?? "none"), Is.EqualTo((settled.Verdict, settled.Execution)));
            if (settled.Verdict == ProofResultWords.ACCEPTED)
                Assert.That(ruling.Exports(settled), Has.All.Property("Sha256").EqualTo(row!.ExportSha256), "a confirmation would be asked of the settled export");
        });
    }

    [Test]
    public void ARowWithoutAReviewIsAsItWasTest()
    {
        var ruling = Ruling("a1", null, "r r", "r r r");

        Assert.Multiple(() =>
        {
            Assert.That(ruling.Review, Is.Null);
            Assert.That(ruling.Last, Is.SameAs(ruling.Dispute));
            Assert.That(ruling.Cause, Is.EqualTo(ProofRunWords.OUTCOMES_DIFFER));
        });
    }

    #endregion

    #region Export Tests

    [TestCase("a1", null, null, null, 1)]
    [TestCase("t", "a1 a1", null, null, 2)]
    [TestCase("t", "a1 a2", null, "a2 a2 a1", 3, TestName = "{m}(only the settled digest's, of every round)")]
    [TestCase("a-", null, null, null, 0)]
    [TestCase("a1", null, "a- a-", null, 1, TestName = "{m}(the first answer's, when the re-check could not make one)")]
    [TestCase("a-", null, "a1 a1", null, 2, TestName = "{m}(the re-check's, when the first could not)")]
    [TestCase("n1", null, null, null, 0, TestName = "{m}(a native evaluation is never confirmed)")]
    [TestCase("r", null, null, null, 0)]
    [TestCase("t", "a1 a2", null, "", 0, TestName = "{m}(a disputed row has none)")]
    public void AConfirmationIsAskedWithTheSettledExportTest(string items, string? repair, string? recheck, string? dispute, int exports)
    {
        var ruling = Ruling(items, repair, recheck, dispute);
        var settled = ProofRowSettlement.Settle(ruling.State());
        var found = ruling.Exports(settled);

        Assert.That(found, Has.Count.EqualTo(exports));
        Assert.That(found.Select(export => export.BlobId), Is.Unique);
        if (exports > 0)
            Assert.That(found, Has.All.Property("Sha256").EqualTo(ruling.RowOf(settled)!.Export!.Sha256));
    }

    #endregion

    #region Tools

    private static ProofRowRuling Ruling(string items, string? repair, string? recheck, string? dispute)
    {
        return ProofRowRuling.Of(ProofRunRecords.Item(items)!, ProofRunRecords.Item(repair), ProofRunRecords.Item(recheck), ProofRunRecords.Item(dispute));
    }

    #endregion
}
