using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Plan;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// The cut of a run's items into packages: every item in exactly one, a challenge key in one unless it is
/// larger than a package, none above what a node takes, one at most below the least and none too small for
/// a pool while another has room, and the same cut each time, from the items alone.
/// </summary>
[TestFixture]
public sealed class ProofPlanPackagesTests
{
    #region Constants

    private const int SEED = 20261203;
    private const int ROUNDS = 4_000;

    /// <summary>The shapes a fuzzed run's keys are drawn from: the most items of a key, and how often one is drawn near the edges of a package.</summary>
    private static readonly (int Most, int Edges)[] SHAPES = [(1, 0), (3, 0), (40, 0), (200, 3), (300, 2), (900, 2)];

    private static readonly int[] EDGES = [1, 63, 64, 65, 128, 191, 192, 193, 255, 256, 257, 511, 512, 513];

    #endregion

    #region Rule Tests

    [TestCase(0, 64)]
    [TestCase(1, 64)]
    [TestCase(1_000, 64)]
    [TestCase(8_192, 64)]
    [TestCase(8_193, 65)]
    [TestCase(10_000, 79)]
    [TestCase(32_768, 256)]
    [TestCase(1_000_000, 256)]
    public void APackageIsFilledWithMoreItemsWhenThereWouldBeTooManyPackagesTest(int items, int fill)
    {
        Assert.That(ProofPlanPackages.Fill(items), Is.EqualTo(fill));
    }

    [Test]
    public void TheLeastIsWorthAPoolOnTheLargestMachineTest()
    {
        // A node checks a package through pooled processes when it has more than two items for each process,
        // and runs at most sixteen of them.
        Assert.That(ProofPlanPackages.UNPOOLED_ITEMS, Is.EqualTo(2 * 16));
        Assert.That(ProofPlanPackages.LEAST_ITEMS, Is.GreaterThan(ProofPlanPackages.UNPOOLED_ITEMS));
        Assert.That(ProofPlanPackages.MAX_ITEMS - ProofPlanPackages.LEAST_ITEMS, Is.GreaterThanOrEqualTo(ProofPlanPackages.LEAST_ITEMS), "a key that finds no room beside less than the least has the least itself");
        Assert.That(ProofPlanPackages.MAX_ITEMS, Is.EqualTo(256));
    }

    [TestCase("", "")]
    [TestCase("1", "1")]
    [TestCase("64", "64")]
    [TestCase("256", "256")]
    [TestCase("257", "256,1")]
    [TestCase("100,100,100", "100,100,100")]
    [TestCase("10,60,30,40", "70,70")]
    [TestCase("10,250,60", "70,250")]
    [TestCase("10,246", "256")]
    [TestCase("10,247", "10,247")]
    [TestCase("63,193,2", "256,2")]
    [TestCase("70,5", "75")]
    [TestCase("64,32", "96")]
    [TestCase("64,33", "64,33")]
    [TestCase("20", "20")]
    [TestCase("600,40,30", "256,256,88,70")]
    public void KeysFillPackagesInOrderTest(string keys, string packages)
    {
        Assert.That(string.Join(',', ProofPlanPackages.Of(Numbers(keys)).Sizes), Is.EqualTo(packages));
    }

    [Test]
    public void AKeyIsInOnePackageUnlessItIsLargerThanOneTest()
    {
        var plan = ProofPlanPackages.Of([40, 256, 700, 30]);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Pieces.Where(piece => piece.Group == 1).Select(piece => piece.Items), Is.EqualTo(new[] { 256 }));
            Assert.That(plan.Pieces.Where(piece => piece.Group == 2).Select(piece => piece.Items), Is.EqualTo(new[] { 256, 256, 188 }), "cut at what a package takes");
            Assert.That(plan.Pieces.Where(piece => piece.Group == 0).Select(piece => piece.Package), Is.EqualTo(plan.Pieces.Where(piece => piece.Group == 2).Select(piece => piece.Package).TakeLast(1)), "what is left of the large one goes on beside others");
            Assert.That(plan.Largest, Is.EqualTo(256));
        });
    }

    [Test]
    public void AKeyWithoutAnItemIsNoPlanTest()
    {
        Assert.That(() => ProofPlanPackages.Of([3, 0, 1]), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(() => ProofPlanPackages.Of(null!), Throws.ArgumentNullException);
        Assert.That(ProofPlanPackages.Of([]).Largest, Is.Zero);
    }

    #endregion

    #region Fuzz Tests

    [Test]
    public void EveryItemIsInOnePackageAndEveryPackageWithinItsBoundsTest()
    {
        var random = new Random(SEED);
        var (packages, items, small) = (0L, 0L, 0);
        for (var round = 0; round < ROUNDS; round++)
        {
            var groups = Groups(random);
            var plan = ProofPlanPackages.Of(groups);
            Hold(groups, plan);

            Assert.That(ProofPlanPackages.Of([.. groups]).Pieces, Is.EqualTo(plan.Pieces), "the same items, the same packages");
            packages += plan.Sizes.Count;
            items += groups.Sum();
            small += plan.Sizes.Count(size => size < ProofPlanPackages.LEAST_ITEMS);
        }

        TestContext.Out.WriteLine($"{ROUNDS} runs, {items:N0} items in {packages:N0} packages, {small} of them below the least of {ProofPlanPackages.LEAST_ITEMS}");
        Assert.That(small, Is.GreaterThan(0).And.LessThan(ROUNDS));
    }

    [Test]
    public void AMillionKeysAreCutInAMomentTest()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var plan = ProofPlanPackages.Of([.. Enumerable.Repeat(1, ProofInputLimits.ITEMS)]);
        TestContext.Out.WriteLine($"{ProofInputLimits.ITEMS:N0} keys of one item in {plan.Sizes.Count:N0} packages in {watch.ElapsedMilliseconds} ms");

        Assert.That(plan.Sizes, Has.Count.EqualTo(3_907), "256 in each but the last, which has what is left");
        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(20)));
    }

    #endregion

    #region Tools

    private static void Hold(IReadOnlyList<int> groups, ProofPlanPackages plan)
    {
        Assert.That(plan.Pieces.Select(piece => piece.Group), Is.Ordered, "the keys in the set's order");

        var (inGroups, inPackages) = (new int[groups.Count], new int[plan.Sizes.Count]);
        var pieces = new int[groups.Count];
        foreach (var piece in plan.Pieces)
        {
            inGroups[piece.Group] += piece.Items;
            inPackages[piece.Package] += piece.Items;
            pieces[piece.Group]++;
        }

        Assert.That(inGroups, Is.EqualTo(groups), "every item of a key is in a package, and in one only");
        Assert.That(inPackages, Is.EqualTo(plan.Sizes));
        Assert.That(plan.Sizes, Is.All.InRange(1, ProofPlanPackages.MAX_ITEMS));
        for (var group = 0; group < groups.Count; group++)
            Assert.That(pieces[group], Is.EqualTo((groups[group] + ProofPlanPackages.MAX_ITEMS - 1) / ProofPlanPackages.MAX_ITEMS), $"a key of {groups[group]} items is cut no more than it must be");

        var small = plan.Sizes.Where(size => size < ProofPlanPackages.LEAST_ITEMS).ToList();
        Assert.That(small, Has.Count.LessThanOrEqualTo(1), "one package at most is below the least");
        if (small.Count == 1 && small[0] <= ProofPlanPackages.UNPOOLED_ITEMS)
            Assert.That(plan.Sizes.Where(size => size >= ProofPlanPackages.LEAST_ITEMS), Is.All.GreaterThan(ProofPlanPackages.MAX_ITEMS - small[0]), "one too small for a pool is there only when no other had room for it");
    }

    private static List<int> Groups(Random random)
    {
        var (most, edges) = SHAPES[random.Next(SHAPES.Length)];
        return [.. Enumerable.Range(0, random.Next(1, 120)).Select(_ => edges > 0 && random.Next(edges) == 0 ? EDGES[random.Next(EDGES.Length)] : 1 + random.Next(most))];
    }

    private static List<int> Numbers(string list)
    {
        return [.. list.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse)];
    }

    #endregion
}
