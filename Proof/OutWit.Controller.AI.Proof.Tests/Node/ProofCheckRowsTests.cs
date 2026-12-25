using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// A row as a node writes it is one the host takes, whatever Lean said: the host refuses the whole package for one row
/// that is none of a node's, so the node keeps to its bounds itself.
/// </summary>
[TestFixture]
public sealed class ProofCheckRowsTests
{
    #region Tests

    // The heartbeats Lean counted, the item's budget, and what the row says: ten times the budget at the most, of which Lean counts a thousand each.
    [TestCase(12_345L, 200_000L, 12_345L)]
    [TestCase(2_000_000_000L, 200_000L, 2_000_000_000L)]
    [TestCase(2_000_000_001L, 200_000L, 2_000_000_000L, TestName = "{m}(compiled code looks at no budget)")]
    [TestCase(long.MaxValue, 200_000L, 2_000_000_000L)]
    [TestCase(2_000_000_001L, 400_000L, 2_000_000_001L)]
    [TestCase(null, 200_000L, null)]
    public void ACountOfHeartbeatsIsCutToTheMostARowMaySayTest(long? counted, long budget, long? said)
    {
        var item = ProofCheckItem.Of(ProofNodeRig.Items(1)[0], budget);
        var result = new ProofCheckResult { Verdict = ProofCheckVerdict.Rejected, Execution = ProofCheckExecution.Completed, SolutionHeartbeats = counted, Lean = "", Name = "", FirstError = "", Axioms = [], RefusedAxioms = [] };

        var row = ProofCheckRows.Of(item, "ticket", result, ProofResultWords.FRESH, null, budget);

        Assert.Multiple(() =>
        {
            Assert.That(row.Row.Heartbeats, Is.EqualTo(said));
            Assert.That(row.Row.Heartbeats ?? 0, Is.LessThanOrEqualTo(ProofIntakeBounds.Heartbeats(budget)));
        });
    }

    #endregion
}
