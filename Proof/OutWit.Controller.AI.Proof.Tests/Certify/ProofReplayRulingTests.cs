using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// What follows from the copies of one package of a <c>replay</c>, case by case beside the one that must go the other
/// way: whether it goes out once more and why, which answer settles it and how, how many machines a certificate may say
/// agreed, and which copies lied. The copies are written short (<see cref="ProofReplayViews"/>).
/// </summary>
[TestFixture]
public sealed class ProofReplayRulingTests
{
    #region First Round Tests

    // The two copies of the first round: what they come to, or why the package goes out once more.
    [TestCase("a a", "settled")]
    [TestCase("a a?", "settled")]
    [TestCase("a? a?", "settled", TestName = "{m}(equal answers without a package are not asked for again)")]
    [TestCase("a", "copies_short", TestName = "{m}(one machine is never enough)")]
    [TestCase("a t", "copies_short")]
    [TestCase("a f", "copies_short")]
    [TestCase("", "copies_short")]
    [TestCase("f f", "copies_short")]
    [TestCase("a b", "outcomes_differ")]
    [TestCase("a A", "audit_differs", TestName = "{m}(other axioms alone are another answer)")]
    [TestCase("a P", "precheck_differs")]
    [TestCase("a D", "digests_differ")]
    [TestCase("a a a +", "surplus", TestName = "{m}(more than were asked for settle nothing, however alike)")]
    [TestCase("a t t +", "surplus")]
    [TestCase("t t", "ended timeout", TestName = "{m}(two programs that ended alike are the package's fault)")]
    [TestCase("m m", "ended memory_cap")]
    [TestCase("u u", "ended unsupported")]
    [TestCase("x1 x1", "ended crashed")]
    [TestCase("x1 x2", "copies_short", TestName = "{m}(another message is another ending)")]
    [TestCase("t m", "copies_short")]
    [TestCase("k k", "copies_short", TestName = "{m}(a cancel is nobody's fault)")]
    [TestCase("t", "copies_short")]
    [TestCase("t f", "copies_short")]
    public void WhatTheFirstRoundComesToTest(string first, string expected)
    {
        var ruling = ProofReplayRuling.First(ProofReplayViews.Read(first), ProofReplayStep.FIRST_COPIES);
        var found = ruling.Cause ?? (ruling.Settled is null ? $"ended {ruling.Execution}" : "settled");

        Assert.That(found, Is.EqualTo(expected));
        if (ruling.Cause is { } cause && cause != ProofRunWords.COPIES_SHORT)
            Assert.That(ProofRunWords.DISPUTE_CAUSES, Has.Member(cause), "a cause is a word of the documents");
    }

    #endregion

    #region Settlement Tests

    // Two machines, then three (null: it was not sent again): the answer, settled by, machines agreed, copies completed of those asked, lies.
    [TestCase("a a", null, "a copies 2 2/2 0")]
    [TestCase("a a?", null, "a copies 1 2/2 0", TestName = "{m}(a copy without a package may be the other one's machine)")]
    [TestCase("a? a?", null, "a copies 0 2/2 0")]
    [TestCase("a", null, "a one_copy 1 1/2 0", TestName = "{m}(one machine's word settles as one machine's)")]
    [TestCase("a?", null, "a one_copy 0 1/2 0")]
    [TestCase("a t", "a", "a one_copy 1 2/5 0", TestName = "{m}(two rounds' one each are not two machines)")]
    [TestCase("a t", "a t t", "a one_copy 1 2/5 0")]
    [TestCase("a? f", "a? f f", "a one_copy 0 2/5 0")]
    [TestCase("a t", "a a a", "a copies 3 4/5 0", TestName = "{m}(a copy lost costs another round and nothing else)")]
    [TestCase("a t", "a a t", "a copies 2 3/5 0")]
    [TestCase("f f", "a a t", "a copies 2 2/5 0")]
    [TestCase("a t", "a a? t", "a copies 1 3/5 0")]
    [TestCase("a t", "b b b", "b copies 3 4/5 1", TestName = "{m}(the first answer does not stand against two machines)")]
    [TestCase("a b", "a a a", "a dispute 3 5/5 1", TestName = "{m}(one wrong in the first round is outvoted and counted)")]
    [TestCase("a b", "a a b", "a dispute 2 5/5 2", TestName = "{m}(one wrong in both rounds is counted twice)")]
    [TestCase("a b", "a a t", "a dispute 2 4/5 1")]
    [TestCase("a A", "a a a", "a dispute 3 5/5 1")]
    [TestCase("a a a +", "a a a", "a dispute 3 6/5 0")]
    [TestCase("a a a +", "b b b", "b dispute 3 6/5 3")]
    [TestCase("a b", "a a a a +", "a dispute 4 6/5 1", TestName = "{m}(more again settle it when each is bound to a machine)")]
    public void APackageSettlesFromItsCopiesTest(string first, string? again, string expected)
    {
        var ruling = Ruling(first, again);

        Assert.Multiple(() =>
        {
            Assert.That(Words(ruling), Is.EqualTo(expected));
            Assert.That(ruling.Execution, Is.EqualTo(ProofResultWords.COMPLETED));
            Assert.That(ruling.Dispute, Is.EqualTo(ruling.SettledBy == ProofRunWords.DISPUTE ? ProofRunWords.RESOLVED : ""));
            Assert.That(ruling.Standing, Is.False);
        });
    }

    // No answer stands: the dispute, how many copies completed of those asked.
    [TestCase("a b", null, "too_few_copies 2/2")]
    [TestCase("a b", "", "too_few_copies 2/2", TestName = "{m}(a round that was not sent asked for nothing)")]
    [TestCase("a b", "a", "too_few_copies 3/5", TestName = "{m}(nor does the round's one machine settle it, though two said it)")]
    [TestCase("a b", "t t t", "too_few_copies 2/5")]
    [TestCase("a b", "a b", "no_majority 4/5")]
    [TestCase("a b", "a b c", "no_majority 5/5")]
    [TestCase("a t", "a b", "no_majority 3/5")]
    [TestCase("a t", "b", "too_few_copies 2/5")]
    [TestCase("a b", "a a b b +", "no_majority 6/5", TestName = "{m}(a tie is none)")]
    [TestCase("a b", "a? a? a? a? +", "surplus_copies 6/5", TestName = "{m}(more than were asked for, unbound, may be one machine's)")]
    public void ADisputeStandsTest(string first, string? again, string expected)
    {
        var ruling = Ruling(first, again);

        Assert.Multiple(() =>
        {
            Assert.That($"{ruling.Dispute} {ruling.CopiesCompleted}/{ruling.CopiesAsked}", Is.EqualTo(expected));
            Assert.That((ruling.Settled, ruling.SettledBy, ruling.MachinesAgreed, ruling.Lies, ruling.Standing), Is.EqualTo(((ProofReplayView?)null, ProofRunWords.DISPUTE, 0, 0, true)), "nothing settled, and nobody is called a liar");
        });
    }

    // No copy completed: the execution the certificate states, whether it was the package's fault.
    [TestCase("t t", null, "timeout alike")]
    [TestCase("x1 x1", null, "crashed alike")]
    [TestCase("t x1", "t t t", "timeout alike")]
    [TestCase("t m", "f f f", "memory_cap", TestName = "{m}(the first of the stops)")]
    [TestCase("t x1", "x1 u t", "timeout")]
    [TestCase("k t", "t t t", "timeout alike")]
    [TestCase("k k", "k k k", "cancelled")]
    [TestCase("f f", "f f f", "unavailable", TestName = "{m}(none ran)")]
    [TestCase("", "", "unavailable")]
    public void APackageWithoutAnAnswerSaysHowItsCopiesEndedTest(string first, string? again, string expected)
    {
        var ruling = Ruling(first, again);

        Assert.Multiple(() =>
        {
            Assert.That(ruling.Execution + (ruling.CrashedAlike ? " alike" : ""), Is.EqualTo(expected));
            Assert.That((ruling.Settled, ruling.SettledBy, ruling.Dispute, ruling.CopiesCompleted), Is.EqualTo(((ProofReplayView?)null, "", "", 0)), "never an answer, and never a dispute");
        });
    }

    [Test]
    public void TheOrderOfTheCopiesChangesNothingTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var (first, again) in new[] { ("a b", "a a b"), ("a t", "a a? t"), ("a b", "a b c"), ("a b", "b b a a +"), ("t m", "f u f"), ("a A", "A A a") })
            {
                var turned = (First: Turned(first), Again: Turned(again));
                Assert.That(Words(Ruling(turned.First, turned.Again)), Is.EqualTo(Words(Ruling(first, again))), $"{first} | {again}");
            }
        });
    }

    #endregion

    #region Tools

    private static ProofReplayRuling Ruling(string first, string? again)
    {
        return ProofReplayRuling.Of(ProofReplayViews.Read(first), ProofReplayStep.FIRST_COPIES, again == null ? null : ProofReplayViews.Read(again), ProofReplayStep.AGAIN_COPIES);
    }

    private static string Words(ProofReplayRuling ruling)
    {
        return $"{ProofReplayViews.WordOf(ruling.Settled)} {ruling.SettledBy} {ruling.MachinesAgreed} {ruling.CopiesCompleted}/{ruling.CopiesAsked} {ruling.Lies}";
    }

    /// <summary>The copies of a round in the other order; the sign of a surplus stays at the end.</summary>
    private static string Turned(string copies)
    {
        var words = copies.Split(' ');
        return string.Join(' ', words.Where(word => word != "+").Reverse().Concat(words.Where(word => word == "+")));
    }

    #endregion
}
