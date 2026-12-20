using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Docs;

/// <summary>
/// Numbers and words that stand in two places because the one cannot be written by the other: they are the same.
/// </summary>
[TestFixture]
public sealed class ProofSharedLimitsTests
{
    #region Tests

    [Test]
    public void TheTrafficReckonsTheCopiesTheFanOutsAskForTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofPlanTraffic.CHALLENGE_COPIES, Is.EqualTo(ProofFanOut.CHALLENGES.Copies));
            Assert.That(ProofPlanTraffic.CONFIRMATION_COPIES, Is.EqualTo(ProofFanOut.CONFIRMATIONS.Copies));
            Assert.That(ProofPlanTraffic.RECHECK_COPIES, Is.EqualTo(ProofFanOut.RECHECKS.Copies));
        });
    }

    [Test]
    public void TheTableOfTheComparatorsEndingsIsOfThePinnedToolchainTest()
    {
        // The table was read off this version's program: with another pin it is read again, and only then moves.
        Assert.That(ProofConfirmEndings.VERIFIER, Is.EqualTo($"lake comparator {ProofProfilePins.LEAN_VERSION}"));
    }

    #endregion
}
