using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Model.Lang;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofLeanFixtures;

namespace OutWit.Controller.AI.Proof.Tests.Check;

/// <summary>
/// The two budgets of an item, from fixed lines of <c>lean --json</c>: the challenge is held to
/// the profile's budget and the solution to the item's, so a challenge that needs more than the
/// item's budget and less than the profile's elaborates, and a solution over the item's budget
/// is <c>budget</c>. The run of the golden set through Lean on the build server is the proof with
/// Lean itself.
/// </summary>
[TestFixture]
public sealed class ProofCheckBudgetTests
{
    #region Constants

    /// <summary>The item's budget, in thousands of heartbeats: what the challenge below takes is more.</summary>
    private const long ITEM_BUDGET = 21;

    /// <summary>What the challenge took to elaborate: more than the item's budget, far less than the profile's.</summary>
    private const long CHALLENGE_HEARTBEATS = 21_477;

    /// <summary>What the solution took before Lean stopped it at the item's budget.</summary>
    private const long SOLUTION_HEARTBEATS = 22_188;

    private const string BUDGET_REACHED = "(deterministic) timeout at `whnf`, maximum number of heartbeats (21) has been reached\nUse `set_option maxHeartbeats <num>` to set the limit.";

    #endregion

    #region Budget Tests

    [Test]
    public void TheChallengesCommandStandsUnderTheProfilesBudgetAndTheSolutionsUnderTheItemsTest()
    {
        var item = Item(ITEM_BUDGET);
        var lines = item.Assembly.Text.Split('\n');

        Assert.Multiple(() =>
        {
            Assert.That(CHALLENGE_HEARTBEATS, Is.GreaterThan(ITEM_BUDGET * 1000).And.LessThan(ProofLangHeader.CHALLENGE_MAX_HEARTBEATS * 1000), "the challenge takes more than the item's budget, less than the profile's");
            Assert.That(lines[2], Is.EqualTo($"set_option maxHeartbeats {ITEM_BUDGET}"), "the item's budget stands before anything of the item");
            Assert.That(lines[CHALLENGE_LINE - 2], Is.EqualTo("set_option maxHeartbeats 200000 in #wit_proof_measure \"challenge\" in"), "the challenge's command is under the profile's budget");
            Assert.That(lines[SOLUTION_LINE - 3], Is.EqualTo("#wit_proof_measure \"solution\" in"), "the solution's is under the item's");
            Assert.That(ProofCheckClassifier.Place(item, CHALLENGE_LINE - 1), Is.EqualTo(ProofCheckPart.Challenge), "the challenge's budget is a line of the challenge's part");
            Assert.That(item.Assembly.Text.Replace($"maxHeartbeats {ITEM_BUDGET}\n", "maxHeartbeats 200000\n"), Is.EqualTo(Item().Assembly.Text), "the item's budget changes nothing but its own line");
        });
    }

    [Test]
    public void AChallengeOverTheItemsBudgetAndUnderTheProfilesElaboratesTest()
    {
        var result = ProofCheckClassifier.Classify(Item(ITEM_BUDGET), Exited(0), Read(SorryWarning(), Report(members => members["challenge"] = Cost(CHALLENGE_HEARTBEATS))), NONCE);

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Accepted));
            Assert.That(result.ChallengeHeartbeats, Is.EqualTo(CHALLENGE_HEARTBEATS));
            Assert.That(result.ChallengeErrors, Is.Zero);
        });
    }

    [Test]
    public void ASolutionOverTheItemsBudgetIsBudgetTest()
    {
        var result = ProofCheckClassifier.Classify(Item(ITEM_BUDGET), Exited(1), Read(SorryWarning(), Error(SOLUTION_LINE, BUDGET_REACHED), Report(members =>
        {
            members["challenge"] = Cost(CHALLENGE_HEARTBEATS);
            members["solution"] = Cost(SOLUTION_HEARTBEATS);
        })), NONCE);

        Assert.Multiple(() =>
        {
            Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.Budget));
            Assert.That(result.ChallengeErrors, Is.Zero);
            Assert.That(result.SolutionErrors, Is.EqualTo(1));
            Assert.That(result.ChallengeHeartbeats, Is.EqualTo(CHALLENGE_HEARTBEATS));
            Assert.That(result.SolutionHeartbeats, Is.EqualTo(SOLUTION_HEARTBEATS));
        });
    }

    [Test]
    public void TheBudgetReachedInTheChallengeIsAChallengeErrorTest()
    {
        // A challenge that does not elaborate within the profile's budget does not elaborate on the profile.
        var result = ProofCheckClassifier.Classify(Item(ITEM_BUDGET), Exited(1), Read(Error(CHALLENGE_LINE, BUDGET_REACHED.Replace("(21)", "(200000)")), Report()), NONCE);

        Assert.That(result.Verdict, Is.EqualTo(ProofCheckVerdict.ChallengeError));
    }

    #endregion

    #region Tools

    private static Dictionary<string, long> Cost(long heartbeats)
    {
        return new Dictionary<string, long> { ["heartbeats"] = heartbeats, ["nanos"] = 40_000_000 };
    }

    #endregion
}
