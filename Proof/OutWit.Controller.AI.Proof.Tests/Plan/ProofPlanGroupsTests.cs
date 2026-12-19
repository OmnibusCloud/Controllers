using OutWit.Controller.AI.Proof.Plan;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// How the confirmations are cut: at most as many a package as a copied cut of that many entries puts in its largest
/// package, and never more than 64, a challenge's together where they fit, every one once.
/// </summary>
[TestFixture]
public sealed class ProofPlanGroupsTests
{
    #region Tests

    // The sizes of the challenges' groups, then those of the packages.
    [TestCase(new int[0], new int[0])]
    [TestCase(new[] { 1 }, new[] { 1 })]
    [TestCase(new[] { 64 }, new[] { 64 })]
    [TestCase(new[] { 30, 34 }, new[] { 64 })]
    [TestCase(new[] { 30, 35 }, new[] { 30, 35 })]
    [TestCase(new[] { 20, 20, 20, 20 }, new[] { 60, 20 })]
    [TestCase(new[] { 65 }, new[] { 64, 1 })]
    [TestCase(new[] { 10, 65, 3 }, new[] { 10, 64, 4 })]
    [TestCase(new[] { 200 }, new[] { 64, 64, 64, 8 })]
    [TestCase(new[] { 1, 128, 1 }, new[] { 1, 64, 64, 1 })]
    public void AChallengesConfirmationsStandTogetherTest(int[] groups, int[] packages)
    {
        var cut = ProofPlanGroups.CutAt([.. groups.SelectMany((size, group) => Enumerable.Repeat(group, size))], ProofPlanGroups.MAX_CONFIRMATIONS);
        Assert.That(cut.Select(package => package.Count), Is.EqualTo(packages));
    }

    // The entries, then how many machines a package goes to, then the most of a package.
    [TestCase(0, 2, 1)]
    [TestCase(1, 2, 1)]
    [TestCase(15, 2, 15)]
    [TestCase(16, 2, 8)]
    [TestCase(60, 2, 9)]
    [TestCase(60, 3, 9)]
    [TestCase(1_000, 2, 17)]
    [TestCase(1_000, 3, 25)]
    [TestCase(10_000, 2, ProofPlanGroups.MAX_CONFIRMATIONS)]
    public void APackageHoldsAsManyAsACopiedCutsLargestTest(int entries, int copies, int most)
    {
        Assert.That(ProofPlanGroups.Most(entries, copies), Is.EqualTo(most));
    }

    [Test]
    public void TheConfirmationsOfOneRunAreCutAsSmallAsTheirCopiesAskTest()
    {
        // Sixty confirmations of fifty-eight challenges, two of them with two each, to two machines.
        var groups = Enumerable.Range(0, 58).SelectMany(group => Enumerable.Repeat(group, group is 10 or 40 ? 2 : 1)).ToList();
        var cut = ProofPlanGroups.Cut(groups, 2);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Select(package => package.Count), Is.EqualTo(new[] { 9, 9, 9, 9, 9, 9, 6 }));
            Assert.That(ProofPlanGroups.Cut(groups, 1).Select(package => package.Count), Is.EqualTo(new[] { 60 }), "once a package, they are the items' cut");
            Assert.That(() => ProofPlanGroups.Cut(groups, 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
        });
    }

    [Test]
    public void EveryConfirmationIsInOnePackageWhateverTheGroupsTest()
    {
        var random = new Random(7);
        for (var run = 0; run < 500; run++)
        {
            var sizes = Enumerable.Range(0, random.Next(12)).Select(_ => random.Next(1, random.Next(2, 150))).ToList();
            var groups = sizes.SelectMany((size, group) => Enumerable.Repeat(group, size)).ToList();
            var cut = ProofPlanGroups.CutAt(groups, ProofPlanGroups.MAX_CONFIRMATIONS);

            var next = 0;
            foreach (var (start, count) in cut)
            {
                Assert.That(start, Is.EqualTo(next));
                Assert.That(count, Is.InRange(1, ProofPlanGroups.MAX_CONFIRMATIONS));
                next += count;
            }

            Assert.That(next, Is.EqualTo(groups.Count));

            // Only a group larger than a package is in two of them.
            for (var group = 0; group < sizes.Count; group++)
            {
                var begins = groups.IndexOf(group);
                var holders = cut.Count(package => package.Start < begins + sizes[group] && package.Start + package.Count > begins);
                if (sizes[group] <= ProofPlanGroups.MAX_CONFIRMATIONS)
                    Assert.That(holders, Is.EqualTo(1), string.Join(",", sizes));
            }
        }
    }

    #endregion
}
