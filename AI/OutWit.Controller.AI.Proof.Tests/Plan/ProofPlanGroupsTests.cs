using OutWit.Controller.AI.Proof.Plan;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// How the confirmations are cut: at most 64 a package, a challenge's together where they fit, every one once.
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
        var cut = ProofPlanGroups.Cut([.. groups.SelectMany((size, group) => Enumerable.Repeat(group, size))]);
        Assert.That(cut.Select(package => package.Count), Is.EqualTo(packages));
    }

    [Test]
    public void EveryConfirmationIsInOnePackageWhateverTheGroupsTest()
    {
        var random = new Random(7);
        for (var run = 0; run < 500; run++)
        {
            var sizes = Enumerable.Range(0, random.Next(12)).Select(_ => random.Next(1, random.Next(2, 150))).ToList();
            var groups = sizes.SelectMany((size, group) => Enumerable.Repeat(group, size)).ToList();
            var cut = ProofPlanGroups.Cut(groups);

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
