using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// What two answers to one item are compared by, pair by pair: equal, contradicting each other, on either side of
/// the budget, a lie against the other; and what never counts.
/// </summary>
[TestFixture]
public sealed class ProofAnswerKeyTests
{
    #region Pair Tests

    // verdict:axioms:export of either answer, then whether they are equal, contradict each other, are a flip, and the first is a lie against the second.
    [TestCase("rejected::", "rejected::", true, false, false, false)]
    [TestCase("rejected::", "incomplete:sorryAx:", false, true, false, true)]
    [TestCase("incomplete:sorryAx:", "incomplete:propext,sorryAx:", false, true, false, true)]
    [TestCase("accepted:propext:1", "accepted:propext:1", true, false, false, false)]
    [TestCase("accepted:propext:1", "accepted:propext:2", false, true, false, true)]
    [TestCase("accepted:propext:1", "accepted:Quot.sound:1", false, true, false, true)]
    [TestCase("accepted:propext:1", "accepted:propext:", false, false, false, false)]
    [TestCase("accepted:propext:", "accepted:propext:", true, false, false, false)]
    [TestCase("accepted:propext:1", "rejected::", false, true, false, true)]
    [TestCase("budget::", "budget::", true, false, false, false)]
    [TestCase("budget::", "rejected::", false, true, true, false)]
    [TestCase("budget::", "accepted:propext:1", false, true, true, false)]
    public void TwoAnswersAreComparedTest(string one, string other, bool equal, bool contradict, bool flip, bool lie)
    {
        foreach (var (left, right) in new[] { (Key(one), Key(other)), (Key(other), Key(one)) })
        {
            Assert.Multiple(() =>
            {
                Assert.That(left == right, Is.EqualTo(equal), "equal");
                Assert.That(left.Contradicts(right), Is.EqualTo(contradict), "contradict");
                Assert.That(left.IsFlip(right), Is.EqualTo(flip), "a flip");
                Assert.That(left.IsLieAgainst(right), Is.EqualTo(lie), "a lie");
            });
        }
    }

    [Test]
    public void NothingElseOfARowIsComparedTest()
    {
        var one = new ProofResultData { Verdict = "accepted", Axioms = ["propext"], ExportSha256 = "1", Execution = "completed", Heartbeats = 10, Seconds = 1, Path = "pool" };
        var other = new ProofResultData { Verdict = "accepted", Axioms = ["propext"], ExportSha256 = "1", Execution = "completed", Heartbeats = 12, Seconds = 9, Path = "fresh", ErrorKind = "other", Errors = 3 };
        var settled = new ProofRowAnswerData { Verdict = "accepted", Axioms = ["propext"], ExportSha256 = "1", Copies = 2, Machines = 2 };

        Assert.Multiple(() =>
        {
            Assert.That(ProofAnswerKey.Of(one), Is.EqualTo(ProofAnswerKey.Of(other)));
            Assert.That(ProofAnswerKey.Of(one), Is.EqualTo(ProofAnswerKey.Of(settled)), "a settled answer has the key of the rows it was settled from");
        });
    }

    #endregion

    #region Tools

    private static ProofAnswerKey Key(string answer)
    {
        var parts = answer.Split(':');
        return ProofAnswerKey.Of(new ProofResultData { Verdict = parts[0], Axioms = [.. parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries)], ExportSha256 = parts[2] });
    }

    #endregion
}
