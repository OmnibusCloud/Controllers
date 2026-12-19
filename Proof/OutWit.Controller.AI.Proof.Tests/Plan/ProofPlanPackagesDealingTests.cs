using System.Globalization;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Controller.Grid.Model;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Plan;

/// <summary>
/// A model of the copied fan-outs of a run on a pool: the packages of the plan's cut, their copies planned and dealt by
/// the Grid controller's own code (its replica planner, then its allocator by the machines' benchmark rates, as
/// <c>Grid.ForEach</c> calls them), and each machine's share then timed with what a measured run took. A fan-out waits
/// for every copy, so its wall is the longest share.
/// <para>
/// The figures are those of a run of 128 items on three machines: one of sixteen cores that a preparation gave a degree
/// of 15, and two of 16 GB given a degree of 1. Their <c>Proof.CheckBatch</c> rates were 4.806, 0.331 and 0.273. The
/// re-checks were 126 items in one package of two copies: 97 s on the fast machine and 2,114 s on the first slow one.
/// The challenges were 58 in one package of three copies: 72 s, 1,518 s and 2,185 s. The second slow machine re-checked
/// nothing, so it is given the first one's seconds an item over its own lower rate. A package costs a machine what it
/// does before its first entry: for a package of items, its pooled process imports the profile, about nine seconds,
/// and it is fetched and sent back, about one (a package of two items that both ran to their wall cap of 65 s took
/// 66 s on the fast machine, and 131 s on a slow one, which ran them one after the other); a package checked
/// through fresh processes pays an import for each of them instead, as many at once as the machine's degree; a
/// challenge has a process of its own anyway, so its package costs about one second. The measured shares are those
/// costs and a time an entry. A machine works on two packages at once, so with more than one process the costs of
/// its later packages are half hidden behind the other's work; a machine of one process runs one program at a time.
/// </para>
/// <para>
/// Old is the cut of 1.0.2, by the entries alone, which made one package of either fan-out; new is the copied cut. The
/// bound is what no cut can beat: every machine holds one copy of a package at the most, so the machines together
/// run the copies of every entry, and none runs more than one copy of each.
/// </para>
/// <para>
/// A second pool is that of a later run of the same items, with the copied cut: four machines, of degrees 14, 7, 2 and
/// 1, whose rates were 4.811, 0.946, 0.293 and 0.262. Its re-checks took 566 s and its challenges, of three copies,
/// 937 s, and the model deals it what Grid dealt it. On either pool the challenges are dealt here in three copies, as
/// they were, and in two, as they are; and on the second one by the rates it had and by those the benchmark gives such
/// machines now (<see cref="Benchmark.ProofBenchmarkRateTests"/>).
/// </para>
/// </summary>
[TestFixture]
public sealed class ProofPlanPackagesDealingTests
{
    #region Constants

    private const int RECHECKS = 126;
    private const int CHALLENGES = 58;

    private const double FAST_RATE = 4.806;
    private const double SLOW_1_RATE = 0.331;
    private const double SLOW_2_RATE = 0.273;

    private const int FAST_DEGREE = 15;
    private const int SLOW_DEGREE = 1;

    private const double FAST_RECHECKS_SECONDS = 97;
    private const double SLOW_1_RECHECKS_SECONDS = 2_114;
    private const double FAST_CHALLENGES_SECONDS = 72;
    private const double SLOW_1_CHALLENGES_SECONDS = 1_518;
    private const double SLOW_2_CHALLENGES_SECONDS = 2_185;

    /// <summary>What a pooled package of items costs a machine before its first item: the profile's import, and its fetching and sending back.</summary>
    private const double CHECK_PACKAGE_SECONDS = IMPORT_SECONDS + HANDLING_SECONDS;

    /// <summary>What a package of challenges costs a machine beside its challenges, each of which runs a process of its own.</summary>
    private const double CHALLENGE_PACKAGE_SECONDS = HANDLING_SECONDS;

    /// <summary>The copies of a challenge before two machines were asked first.</summary>
    private const int CHALLENGE_COPIES_BEFORE = 3;

    private const double IMPORT_SECONDS = 9;
    private const double HANDLING_SECONDS = 1;

    private const int SEEDS = 20;

    #endregion

    #region Measured Pool Tests

    [Test]
    public void TheMeasuredPoolsRechecksEndNearTheirBoundTest()
    {
        var pool = Measured();
        var (old, cut, bound) = Walls("the measured pool, re-checks", pool, RECHECKS, ProofFanOut.RECHECKS.Copies, Kind.Check);

        Assert.Multiple(() =>
        {
            Assert.That(old, Is.EqualTo(SLOW_1_RECHECKS_SECONDS).Within(0.5), "the old cut's wall is the measured one: the whole package on the first slow machine");
            Assert.That(bound, Is.EqualTo(RECHECKS / (1 / pool[1].Check + 1 / pool[2].Check)).Within(1), "the slow machines run one copy of every item between them");
            Assert.That(cut, Is.LessThan(bound * 1.15), "the new cut ends within a few packages of the bound");
            Assert.That(cut, Is.LessThan(old * 0.65));
        });
    }

    [Test]
    public void TheMeasuredPoolsChallengesEndInHalfTheTimeInTwoCopiesTest()
    {
        var three = Walls("the measured pool, challenges in three copies", Measured(), CHALLENGES, CHALLENGE_COPIES_BEFORE, Kind.Challenge);
        var two = Walls("the measured pool, challenges in two copies", Measured(), CHALLENGES, ProofFanOut.CHALLENGES.Copies, Kind.Challenge);

        Assert.Multiple(() =>
        {
            Assert.That(three.Old, Is.EqualTo(SLOW_2_CHALLENGES_SECONDS).Within(0.5), "the old cut's wall is the measured one: the slowest of three machines");
            Assert.That(three.Bound, Is.EqualTo(SLOW_2_CHALLENGES_SECONDS - CHALLENGE_PACKAGE_SECONDS).Within(1), "three copies on three machines: every machine exports every challenge, whatever the cut");
            Assert.That(three.Cut, Is.LessThan(three.Old * 1.01), "the new cut costs no more than its packages' own seconds");
            Assert.That(two.Cut, Is.LessThan(three.Cut / 2), "in two copies the slow machines share one of every challenge between them");
            Assert.That(two.Cut, Is.LessThan(two.Bound * 1.15));
        });
    }

    [Test]
    public void TheSecondMeasuredPoolEndsItsChallengesInHalfTheTimeInTwoCopiesTest()
    {
        var three = Walls("the second measured pool, challenges in three copies", Second(), CHALLENGES, CHALLENGE_COPIES_BEFORE, Kind.Challenge);
        var two = Walls("the second measured pool, challenges in two copies", Second(), CHALLENGES, ProofFanOut.CHALLENGES.Copies, Kind.Challenge);

        Assert.Multiple(() =>
        {
            Assert.That(three.Cut, Is.EqualTo(937).Within(3), "what the run took");
            Assert.That(two.Cut, Is.LessThan(three.Cut / 2));
        });
    }

    [Test]
    public void TheSecondMeasuredPoolIsDealtBetterByTheRatesTheBenchmarkGivesNowTest()
    {
        var rechecks = Walls("the second measured pool, re-checks", Second(), RECHECKS, ProofFanOut.RECHECKS.Copies, Kind.Check);
        var dealt = Walls("the second measured pool, re-checks by the new rates", Second(Kind.Check), RECHECKS, ProofFanOut.RECHECKS.Copies, Kind.Check);
        var challenges = Walls("the second measured pool, challenges in three copies", Second(), CHALLENGES, CHALLENGE_COPIES_BEFORE, Kind.Challenge);
        var exported = Walls("the second measured pool, challenges in two copies by the new rates", Second(Kind.Challenge), CHALLENGES, ProofFanOut.CHALLENGES.Copies, Kind.Challenge);

        Assert.Multiple(() =>
        {
            Assert.That(rechecks.Cut, Is.EqualTo(566).Within(3), "what the run took");
            Assert.That(dealt.Cut, Is.LessThan(rechecks.Cut), "the machine that ended last is given less");
            Assert.That(exported.Cut, Is.LessThan(challenges.Cut / 2));
        });
    }

    #endregion

    #region Pool Tests

    [Test]
    public void EqualMachinesShareTheCopiesTest()
    {
        var pool = Enumerable.Range(1, 6).Select(machine => Slow($"slow-{machine}", SLOW_1_RATE, SLOW_1_RECHECKS_SECONDS, SLOW_1_CHALLENGES_SECONDS)).ToList();
        var (oldRechecks, rechecks, rechecksBound) = Walls("six equal machines, re-checks", pool, RECHECKS, ProofFanOut.RECHECKS.Copies, Kind.Check);
        var (oldChallenges, challenges, challengesBound) = Walls("six equal machines, challenges", pool, CHALLENGES, ProofFanOut.CHALLENGES.Copies, Kind.Challenge);

        Assert.Multiple(() =>
        {
            Assert.That(rechecks, Is.LessThan(oldRechecks / 2), "six machines share what two did");
            Assert.That(rechecks, Is.LessThan(rechecksBound * 1.35));
            Assert.That(challenges, Is.LessThan(oldChallenges * 0.65), "six machines share what two did");
            Assert.That(challenges, Is.LessThan(challengesBound * 1.35));
        });
    }

    [Test]
    public void OneMachineACopyPaysOnlyThePackagesOwnCostTest()
    {
        var slow = new[] { 1, 2 }.Select(machine => Slow($"slow-{machine}", SLOW_1_RATE, SLOW_1_RECHECKS_SECONDS, SLOW_1_CHALLENGES_SECONDS)).ToList();
        var fast = new[] { 1, 2 }.Select(machine => Fast($"fast-{machine}")).ToList();
        var rechecks = Walls("one slow machine a copy, re-checks", slow, RECHECKS, ProofFanOut.RECHECKS.Copies, Kind.Check);
        var challenges = Walls("one slow machine a copy, challenges", slow, CHALLENGES, ProofFanOut.CHALLENGES.Copies, Kind.Challenge);
        var fastRechecks = Walls("one fast machine a copy, re-checks", fast, RECHECKS, ProofFanOut.RECHECKS.Copies, Kind.Check);
        var fastChallenges = Walls("one fast machine a copy, challenges", fast, CHALLENGES, ProofFanOut.CHALLENGES.Copies, Kind.Challenge);
        var packages = ProofPlanPackages.Of(RECHECKS, ProofFanOut.RECHECKS.Copies).Count;

        Assert.Multiple(() =>
        {
            // Every machine runs every entry, whatever the cut: what more packages cost is their own seconds.
            Assert.That(rechecks.Cut - rechecks.Old, Is.EqualTo((packages - 1) * CHECK_PACKAGE_SECONDS).Within(1));
            Assert.That(challenges.Cut, Is.LessThan(challenges.Old * 1.01));
            Assert.That(fastRechecks.Cut - fastRechecks.Old, Is.LessThan(packages * CHECK_PACKAGE_SECONDS), "a fast machine checks a small package through fresh processes, and hides half of each package's cost");
            Assert.That(fastChallenges.Cut, Is.LessThan(fastChallenges.Old * 1.1));
        });
    }

    [Test]
    public void AFastMachineAmongSlowOnesTakesACopyOfEveryPackageTest()
    {
        var pool = new[] { Fast("fast") }.Concat(Enumerable.Range(1, 5).Select(machine => Slow($"slow-{machine}", SLOW_1_RATE, SLOW_1_RECHECKS_SECONDS, SLOW_1_CHALLENGES_SECONDS))).ToList();
        var rechecks = Walls("one fast and five slow machines, re-checks", pool, RECHECKS, ProofFanOut.RECHECKS.Copies, Kind.Check);
        var challenges = Walls("one fast and five slow machines, challenges", pool, CHALLENGES, ProofFanOut.CHALLENGES.Copies, Kind.Challenge);

        Assert.Multiple(() =>
        {
            Assert.That(rechecks.Cut, Is.LessThan(rechecks.Bound * 1.2));
            Assert.That(challenges.Cut, Is.LessThan(challenges.Bound * 1.6), "seven packages for five machines: two of them for some, and none is cut");
            Assert.That(rechecks.Cut, Is.LessThan(rechecks.Old / 4));
            Assert.That(challenges.Cut, Is.LessThan(challenges.Old / 2));
        });
    }

    #endregion

    #region Tools

    /// <summary>The three machines the figures were measured on.</summary>
    private static List<Machine> Measured()
    {
        var first = Slow("slow-1", SLOW_1_RATE, SLOW_1_RECHECKS_SECONDS, SLOW_1_CHALLENGES_SECONDS);
        var second = Slow("slow-2", SLOW_2_RATE, 0, SLOW_2_CHALLENGES_SECONDS) with { Check = first.Check * SLOW_1_RATE / SLOW_2_RATE };
        return [Fast("fast"), first, second];
    }

    /// <summary>
    /// The four machines of the later run: its seconds an entry, less the packages' own, and the rates it dealt by; or the
    /// rates the benchmark gives such machines now, one for each kind of work.
    /// </summary>
    private static List<Machine> Second(Kind? benchmark = null)
    {
        return
        [
            new Machine("fast", Rate(4.811, 0.76, 0.71), 14, 0.594, 1.364), new Machine("middle", Rate(0.946, 0.14, 0.14), 7, 5.496, 7.688),
            new Machine("slow-1", Rate(0.293, 0.073, 0.052), 2, 14.808, 17.779), new Machine("slow-2", Rate(0.262, 0.043, 0.026), 1, 21.818, 37.364)
        ];

        double Rate(double then, double check, double challenge)
        {
            return benchmark switch { null => then, Kind.Check => check, _ => challenge };
        }
    }

    private static Machine Fast(string name)
    {
        return new Machine(name, FAST_RATE, FAST_DEGREE, (FAST_RECHECKS_SECONDS - CHECK_PACKAGE_SECONDS) / RECHECKS, (FAST_CHALLENGES_SECONDS - CHALLENGE_PACKAGE_SECONDS) / CHALLENGES);
    }

    private static Machine Slow(string name, double rate, double rechecks, double challenges)
    {
        return new Machine(name, rate, SLOW_DEGREE, (rechecks - CHECK_PACKAGE_SECONDS) / RECHECKS, (challenges - CHALLENGE_PACKAGE_SECONDS) / CHALLENGES);
    }

    /// <summary>The walls of a fan-out under the old cut and the new one (the longest over the seeds of Grid's planner), and the bound, stated in the log.</summary>
    private static (double Old, double Cut, double Bound) Walls(string what, IReadOnlyList<Machine> pool, int entries, int copies, Kind kind)
    {
        var old = Sizes(ProofPlanPackages.Of(entries));
        var cut = Sizes(ProofPlanPackages.Of(entries, copies));
        var oldWall = Enumerable.Range(0, SEEDS).Max(seed => Deal(pool, old, copies, kind, seed).Wall);
        var walls = Enumerable.Range(0, SEEDS).Select(seed => Deal(pool, cut, copies, kind, seed)).ToList();
        var worst = walls.MaxBy(dealt => dealt.Wall)!;
        var bound = Bound(pool, entries, copies, kind);

        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{what}: old {old.Count} package(s) {Minutes(oldWall)}; new {cut.Count} of {cut.Min()} to {cut.Max()} {Minutes(worst.Wall)} (best seed {Minutes(walls.Min(dealt => dealt.Wall))}); bound {Minutes(bound)}"));
        TestContext.Out.WriteLine("    new, worst seed: " + string.Join("; ", worst.Shares.Select(share => string.Create(CultureInfo.InvariantCulture, $"{share.Name} {share.Packages} package(s), {share.Entries} entries, {share.Seconds:F0} s"))));
        return (oldWall, worst.Wall, bound);
    }

    /// <summary>The packages' copies planned and dealt by Grid's own code, and each machine's share timed.</summary>
    private static Dealt Deal(IReadOnlyList<Machine> pool, IReadOnlyList<int> sizes, int copies, Kind kind, int seed)
    {
        var random = new Random(seed);
        var nodes = pool.Select(machine => new ModelNode(machine)).ToList();
        var slots = WitGridReplicaPlanner.Plan(sizes.Count, copies, 1.0, nodes.Count, random.Next) ?? [.. Enumerable.Range(0, sizes.Count)];
        var executions = slots.GroupBy(slot => slot).ToDictionary(group => group.Key, group => group.Count());

        // As Grid.ForEach builds them: a task an execution, its work the package's entries, longest first.
        var tasks = slots.Select(slot => new WitGridTask { Work = Math.Max(1, sizes[slot]), ReplicaOf = executions[slot] > 1 ? slot : null }).OrderByDescending(task => task.Work).ToList();
        var groups = WitGridTaskAllocator.Allocate(nodes, tasks);

        var shares = groups.Select(group =>
        {
            var machine = ((ModelNode)group.Node).Machine;
            var seconds = group.Select((task, place) => PackageSeconds(machine, (int)task.Work, kind) / (place == 0 ? 1 : Math.Min(ProofNode.TURNS, machine.Degree)) + task.Work * machine.Of(kind)).Sum();
            return new Share(machine.Name, group.Count, (int)group.TotalWork, seconds);
        }).ToList();

        return new Dealt(shares.Max(share => share.Seconds), shares);
    }

    /// <summary>What a package costs a machine before its first entry.</summary>
    private static double PackageSeconds(Machine machine, int entries, Kind kind)
    {
        if (kind == Kind.Challenge)
            return CHALLENGE_PACKAGE_SECONDS;

        // A package of two items or fewer for each process runs each in a fresh process, which imports the profile itself.
        if (entries > ProofPackageTaskCheck.POOL_ITEMS * machine.Degree)
            return CHECK_PACKAGE_SECONDS;

        var together = Math.Min(machine.Degree, entries);
        return HANDLING_SECONDS + Math.Ceiling((double)entries / together) * IMPORT_SECONDS;
    }

    /// <summary>
    /// The shortest wall any cut could reach, without the packages' own costs: the time in which the machines, each
    /// running at most one copy of every entry, run all the copies.
    /// </summary>
    private static double Bound(IReadOnlyList<Machine> pool, int entries, int copies, Kind kind)
    {
        double low = 0, high = 1e7;
        for (var step = 0; step < 200; step++)
        {
            var wall = (low + high) / 2;
            if (pool.Sum(machine => Math.Min(entries, wall / machine.Of(kind))) >= (double)copies * entries)
                high = wall;
            else
                low = wall;
        }

        return high;
    }

    private static List<int> Sizes(ProofPlanPackages packages)
    {
        return [.. Enumerable.Range(0, packages.Count).Select(package => packages.ItemsOf(package).Count)];
    }

    private static string Minutes(double seconds)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{seconds:F0} s ({seconds / 60:F1} min)");
    }

    #endregion

    #region Types

    private enum Kind
    {
        Check,
        Challenge
    }

    /// <summary>A machine of the model: its benchmark rate, its degree, and its seconds an entry of either kind.</summary>
    private sealed record Machine(string Name, double Rate, int Degree, double Check, double Challenge)
    {
        public double Of(Kind kind)
        {
            return kind == Kind.Check ? Check : Challenge;
        }
    }

    /// <summary>A machine's share: its packages, their entries and its seconds.</summary>
    private sealed record Share(string Name, int Packages, int Entries, double Seconds);

    /// <summary>A fan-out dealt: its wall and every share.</summary>
    private sealed record Dealt(double Wall, IReadOnlyList<Share> Shares);

    /// <summary>A machine as the allocator sees it: an id and a measured rate.</summary>
    private sealed class ModelNode(Machine machine) : IWitEngineActivityNode
    {
        public Guid NodeId { get; } = Guid.NewGuid();

        public IWitBenchmarkResult BenchmarkResult { get; } = new WitBenchmarkResult { Rate = machine.Rate, Iterations = 3 };

        public Machine Machine { get; } = machine;
    }

    #endregion
}
