using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// The entries a profile is made ready by: one a machine, bounded, of a type a server keeps a job's variable of; and
/// where there is nothing to send, words that say why and no empty plan.
/// </summary>
[TestFixture]
public sealed class ProofPlanPreparationsTests
{
    #region Tests

    [TestCase(1, 1)]
    [TestCase(9, 9)]
    [TestCase(ProofPlanPreparations.MAX_MACHINES, ProofPlanPreparations.MAX_MACHINES)]
    [TestCase(ProofPlanPreparations.MAX_MACHINES + 1, ProofPlanPreparations.MAX_MACHINES)]
    [TestCase(int.MaxValue, ProofPlanPreparations.MAX_MACHINES)]
    public void EveryMachineHasAnEntryAllAlikeTest(int machines, int entries)
    {
        foreach (var profile in new[] { ProofProfilePins.ID, "", null })
            Assert.That(ProofPlanPreparations.Of(profile, machines), Is.EqualTo(Enumerable.Repeat(ProofProfilePins.ID, entries)));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(9)]
    public void TheEntriesAreAListAServerKeepsTest(int machines)
    {
        var entries = ProofPlanPreparations.Of("", machines);

        Assert.That(ProofJobSnapshot.Unkept(entries), Is.Null, $"the entries are a variable of the job, here a {entries.GetType()}");
    }

    [Test]
    public void WhereNothingIsSentTheWordsSayWhyTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(() => ProofPlanPreparations.Of(ProofProfilePins.ID, null), Throws.InvalidOperationException.With.Message.EqualTo(ProofPlanPreparations.UNKNOWN));
            Assert.That(() => ProofPlanPreparations.Of(ProofProfilePins.ID, 0), Throws.InvalidOperationException.With.Message.EqualTo(ProofPlanPreparations.NO_MACHINE));
            Assert.That(() => ProofPlanPreparations.Of("another", 3), Throws.InvalidOperationException.With.Message.EqualTo(ProofPlanPreparations.OTHER_PROFILE));
            Assert.That(() => ProofPlanPreparations.Of(ProofProfilePins.ID.ToUpperInvariant(), 3), Throws.InvalidOperationException.With.Message.EqualTo(ProofPlanPreparations.OTHER_PROFILE), "an id is its letters");
        });
    }

    #endregion
}
