using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Plan;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// The cut of a fan-out's entries into packages: dealt in their order, every entry in exactly one package, the
/// packages within one entry of each other, none above what a node takes and none below the least while there
/// are that many, and the same cut each time, from the number of entries and of copies alone.
/// </summary>
[TestFixture]
public sealed class ProofPlanPackagesTests
{
    #region Constants

    /// <summary>Every number of items up to this one is looked at: past it every package is full.</summary>
    private const int EVERY = 70_000;

    private const int SEED = 20261203;
    private const int ROUNDS = 400;

    #endregion

    #region Rule Tests

    [TestCase(0, 0, 0)]
    [TestCase(1, 1, 1)]
    [TestCase(64, 1, 64)]
    [TestCase(127, 1, 127)]
    [TestCase(128, 2, 64)]
    [TestCase(150, 2, 75)]
    [TestCase(191, 2, 96)]
    [TestCase(192, 3, 64)]
    [TestCase(636, 9, 71)]
    [TestCase(1_000, 15, 67)]
    [TestCase(8_192, 128, 64)]
    [TestCase(8_193, 126, 66)]
    [TestCase(10_000, 126, 80)]
    [TestCase(32_640, 128, 255)]
    [TestCase(32_641, 128, 256)]
    [TestCase(32_768, 128, 256)]
    [TestCase(32_769, 129, 255)]
    [TestCase(100_000, 391, 256)]
    [TestCase(1_000_000, 3_907, 256)]
    public void TheNumberOfItemsSaysThePackagesTest(int items, int packages, int largest)
    {
        var plan = ProofPlanPackages.Of(items);

        Assert.That((plan.Items, plan.Count, plan.Largest), Is.EqualTo((items, packages, largest)));
    }

    // The copied fan-outs: re-checks, repairs and confirmations go to two machines, the others to three.
    [TestCase(0, 2, 0, 0)]
    [TestCase(1, 2, 1, 1)]
    [TestCase(2, 2, 1, 2)]
    [TestCase(15, 2, 1, 15)]
    [TestCase(16, 2, 2, 8)]
    [TestCase(58, 3, 7, 9)]
    [TestCase(60, 2, 7, 9)]
    [TestCase(126, 2, 15, 9)]
    [TestCase(511, 2, 63, 9)]
    [TestCase(512, 2, 64, 8)]
    [TestCase(1_000, 2, 62, 17)]
    [TestCase(1_000, 3, 41, 25)]
    [TestCase(10_000, 2, 63, 159)]
    [TestCase(16_384, 2, 64, 256)]
    [TestCase(100_000, 3, 391, 256)]
    public void TheNumberOfEntriesAndOfCopiesSayThePackagesTest(int entries, int copies, int packages, int largest)
    {
        var plan = ProofPlanPackages.Of(entries, copies);

        Assert.That((plan.Items, plan.Count, plan.Largest), Is.EqualTo((entries, packages, largest)));
    }

    [Test]
    public void OneCopyIsTheItemsCutTest()
    {
        foreach (var items in Enumerable.Range(0, 3_000).Concat([8_192, 8_193, 32_769, 1_000_000]))
            Assert.That(ProofPlanPackages.Of(items, 1).Count, Is.EqualTo(ProofPlanPackages.Of(items).Count), $"{items} items");
    }

    [Test]
    public void ACopiedPackageKeepsTheLargestMachineBusyTest()
    {
        // A node works on two packages at once, with sixteen processes at the most.
        Assert.That(ProofPlanPackages.LEAST_COPIED * Proof.Node.ProofNode.TURNS, Is.GreaterThanOrEqualTo(Proof.Degree.ProofDegree.CEILING));
        Assert.That(ProofPlanPackages.LEAST_COPIED, Is.LessThan(ProofPlanPackages.LEAST_ITEMS));
    }

    [Test]
    public void EveryNumberOfCopiedEntriesMakesPackagesWithinTheBoundsTest()
    {
        foreach (var copies in new[] { 2, 3 })
        {
            for (var entries = 1; entries <= EVERY; entries++)
            {
                var plan = ProofPlanPackages.Of(entries, copies);
                var smallest = entries / plan.Count;
                if (plan.Largest > ProofPlanPackages.MAX_ITEMS || plan.Largest - smallest > 1 || smallest < Math.Min(entries, ProofPlanPackages.LEAST_COPIED))
                    Assert.Fail($"{entries} entries of {copies} copies in {plan.Count} packages of {smallest} to {plan.Largest}");

                // Past the least, and until they are full, they make about as many copies as Grid is dealt of the items.
                var copied = (long)entries * copies;
                var dealt = plan.Count * copies;
                if (copied > (long)ProofPlanPackages.LEAST_COPIED * ProofPlanPackages.TARGET_PACKAGES && copied <= (long)(ProofPlanPackages.MAX_ITEMS - 1) * ProofPlanPackages.TARGET_PACKAGES
                    && (dealt < ProofPlanPackages.TARGET_PACKAGES * ProofPlanPackages.LEAST_COPIED / (ProofPlanPackages.LEAST_COPIED + 1) || dealt > ProofPlanPackages.TARGET_PACKAGES + copies))
                    Assert.Fail($"{entries} entries of {copies} copies in {plan.Count} packages of {plan.Largest}");
            }
        }
    }

    [Test]
    public void TheLeastIsWorthAPoolOnTheLargestMachineTest()
    {
        // A node checks a package through pooled processes when it has more than two items for each process,
        // and runs at most sixteen of them.
        Assert.That(ProofPlanPackages.LEAST_ITEMS, Is.GreaterThan(Proof.Node.ProofPackageTaskCheck.POOL_ITEMS * Proof.Degree.ProofDegree.CEILING));
        Assert.That(ProofPlanPackages.MAX_ITEMS, Is.EqualTo(Proof.Delivery.ProofPackageCodec.MAX_ENTRIES));
    }

    [Test]
    public void ItemsAreDealtInTheSetsOrderTest()
    {
        var plan = ProofPlanPackages.Of(200);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Count, Is.EqualTo(3));
            Assert.That(plan.ItemsOf(0).Take(4), Is.EqualTo(new[] { 0, 3, 6, 9 }));
            Assert.That(plan.ItemsOf(2).Take(4), Is.EqualTo(new[] { 2, 5, 8, 11 }));
            Assert.That(Enumerable.Range(0, 3).Select(package => plan.ItemsOf(package).Count), Is.EqualTo(new[] { 67, 67, 66 }));
            Assert.That(plan.ItemsOf(1)[^1], Is.EqualTo(199));
        });
    }

    [Test]
    public void APackageThereIsNotHasNoItemsTest()
    {
        Assert.That(() => ProofPlanPackages.Of(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => ProofPlanPackages.Of(-1, 2), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => ProofPlanPackages.Of(10, 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => ProofPlanPackages.Of(0).ItemsOf(0), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => ProofPlanPackages.Of(200).ItemsOf(3), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => ProofPlanPackages.Of(200).ItemsOf(-1), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    #endregion

    #region Property Tests

    [Test]
    public void EveryNumberOfItemsMakesPackagesWithinTheBoundsTest()
    {
        for (var items = 1; items <= EVERY; items++)
        {
            var plan = ProofPlanPackages.Of(items);
            var smallest = items / plan.Count;
            if (plan.Largest > ProofPlanPackages.MAX_ITEMS || plan.Largest - smallest > 1 || smallest < Math.Min(items, ProofPlanPackages.LEAST_ITEMS))
                Assert.Fail($"{items} items in {plan.Count} packages of {smallest} to {plan.Largest}");
        }
    }

    [Test]
    public void EveryItemIsInExactlyOnePackageTest()
    {
        var random = new Random(SEED);
        foreach (var items in Enumerable.Range(1, 300).Concat(Enumerable.Range(0, ROUNDS).Select(_ => 1 + random.Next(EVERY))))
        {
            var plan = ProofPlanPackages.Of(items);
            var packages = Enumerable.Range(0, plan.Count).Select(plan.ItemsOf).ToList();
            var times = new int[items];
            foreach (var item in packages.SelectMany(package => package))
                times[item]++;

            Assert.That(times, Is.All.EqualTo(1), $"{items} items");
            Assert.That(packages.Max(package => package.Count) - packages.Min(package => package.Count), Is.LessThanOrEqualTo(1), $"{items} items");
            Assert.That(packages.Max(package => package.Count), Is.EqualTo(plan.Largest), $"{items} items");
        }
    }

    [Test]
    public void ItemsThatStandTogetherAreApartTest()
    {
        // As many neighbours as there are packages: each of them is in another.
        foreach (var items in new[] { 150, 636, 10_000, 100_000 })
        {
            var plan = ProofPlanPackages.Of(items);
            var packageOf = new int[items];
            for (var package = 0; package < plan.Count; package++)
            {
                foreach (var item in plan.ItemsOf(package))
                    packageOf[item] = package;
            }

            for (var first = 0; first + plan.Count <= items; first += 97)
                Assert.That(packageOf.Skip(first).Take(plan.Count).Distinct().Count(), Is.EqualTo(plan.Count), $"{items} items, from {first}");
        }
    }

    [Test]
    public void TheLargestSetIsCutInAMomentTest()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var plan = ProofPlanPackages.Of(ProofInputLimits.ITEMS);
        var items = Enumerable.Range(0, plan.Count).Sum(package => plan.ItemsOf(package).Count);
        TestContext.Out.WriteLine($"{items:N0} items in {plan.Count:N0} packages in {watch.ElapsedMilliseconds} ms");

        Assert.That(items, Is.EqualTo(ProofInputLimits.ITEMS));
        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(20)));
    }

    #endregion
}
