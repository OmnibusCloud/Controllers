using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OutWit.Controller.Grid.Model;
using OutWit.Controller.Grid.Tests.Mock;
using OutWit.Controller.Special.Activities;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Data.References;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Grid.Tests.Model
{
    /// <summary>
    /// Nodes that work on several tasks at once, and say how many: a task gets the speed of one place
    /// and not of the whole node. Where nobody says it, every plan is the one made before.
    /// </summary>
    [TestFixture]
    public class WitGridTaskAllocatorPlacesTests
    {
        #region Constants

        private const double THRESHOLD = 0.02;

        private const double ROUNDING = 1e-9;

        private const int RANDOM_FLEETS = 300;

        #endregion

        #region Tools

        private static IWitEngineActivityNode Node(double rate, string? places, long iterations = 3, string? limit = null)
        {
            var custom = new Dictionary<string, string>();
            if (places != null)
                custom["places"] = places;
            if (limit != null)
                custom["limit"] = limit;

            return new MockActivityNode(new WitBenchmarkResult
            {
                Rate = rate,
                Iterations = iterations,
                Custom = custom.Count == 0 ? null : custom
            });
        }

        private static IWitEngineActivityNode Node(double rate, int places)
        {
            return Node(rate, places.ToString(CultureInfo.InvariantCulture));
        }

        private static List<WitGridTask> Tasks(int count, double work = 1)
        {
            return Enumerable.Range(0, count).Select(_ => MakeTask(work)).ToList();
        }

        private static WitGridTask MakeTask(double work, int? copyOf = null)
        {
            return new WitGridTask
            {
                Work = work,
                ReplicaOf = copyOf,
                Variables = new WitVariableCollection(),
                Activity = new WitActivitySpecialTrace { Message = (WitReference)"obj" }
            };
        }

        private static WitGridTaskGroup? GroupOf(IReadOnlyList<WitGridTaskGroup> groups, IWitEngineActivityNode node)
        {
            return groups.SingleOrDefault(group => group.Node.NodeId == node.NodeId);
        }

        private static int CountOf(IReadOnlyList<WitGridTaskGroup> groups, IWitEngineActivityNode node)
        {
            return GroupOf(groups, node)?.Count ?? 0;
        }

        private static double Seconds(IEnumerable<WitGridTaskGroup> groups)
        {
            return groups.Max(group => group.Eta.TotalSeconds);
        }

        /// <summary>
        /// The plan of 1.4.1, written down here a second time: the longest task first, each to the
        /// node that ends it earliest by its whole rate, then nodes left out while that costs 2 %.
        /// </summary>
        /// <returns>The number of tasks of each node, the fastest node first.</returns>
        private static int[] PlanBefore(double[] rates, double[] works)
        {
            double[] sorted = rates.OrderByDescending(rate => rate).ToArray();
            double[] longestFirst = works.OrderByDescending(work => work).ToArray();

            int used = Math.Min(sorted.Length, longestFirst.Length);
            var (best, seconds) = PlanBefore(sorted, longestFirst, used);
            double limit = seconds * (1 + THRESHOLD);

            for (int nodes = used - 1; nodes >= 1; nodes--)
            {
                var (counts, time) = PlanBefore(sorted, longestFirst, nodes);
                if (time > limit)
                    break;

                best = counts;
            }

            return best.Concat(Enumerable.Repeat(0, rates.Length - best.Length)).ToArray();
        }

        private static (int[] Counts, double Seconds) PlanBefore(double[] rates, double[] works, int nodes)
        {
            var counts = new int[nodes];
            var done = new double[nodes];

            foreach (double work in works)
            {
                int best = 0;
                for (int node = 1; node < nodes; node++)
                {
                    if ((done[node] + work) / rates[node] < (done[best] + work) / rates[best])
                        best = node;
                }

                counts[best]++;
                done[best] += work;
            }

            return (counts, done.Select((work, node) => work / rates[node]).Max());
        }

        /// <summary>
        /// The shortest time equal tasks can take: each goes to the place that ends it earliest, which
        /// no plan can beat when all tasks are as long as each other.
        /// </summary>
        private static double Shortest((double Rate, int Places)[] fleet, int tasks)
        {
            double[] speeds = fleet.SelectMany(node => Enumerable.Repeat(node.Rate / node.Places, node.Places)).ToArray();
            var ends = new PriorityQueue<double, double>();

            foreach (double speed in speeds)
                ends.Enqueue(speed, 1 / speed);

            double longest = 0;

            for (int task = 0; task < tasks; task++)
            {
                ends.TryDequeue(out double speed, out double end);
                longest = Math.Max(longest, end);
                ends.Enqueue(speed, end + 1 / speed);
            }

            return longest;
        }

        #endregion

        #region Nobody Says It Tests

        [TestCase(null)]
        [TestCase("1")]
        public void WithOnePlaceEachThePlanIsTheOneOfBeforeTest(string? places)
        {
            var random = new Random(20261230);

            for (int fleet = 0; fleet < RANDOM_FLEETS; fleet++)
            {
                double[] rates = Enumerable.Range(0, random.Next(1, 12)).Select(_ => 0.5 + random.NextDouble() * 50).ToArray();
                double[] works = Enumerable.Range(0, random.Next(1, 80)).Select(_ => random.NextDouble() * 10).ToArray();

                var nodes = rates.OrderByDescending(rate => rate).Select(rate => Node(rate, places)).ToList();
                var groups = WitGridTaskAllocator.Allocate(nodes, works.Select(work => MakeTask(work)).ToList());

                Assert.That(nodes.Select(node => CountOf(groups, node)), Is.EqualTo(PlanBefore(rates, works)), $"fleet {fleet}");
                Assert.That(groups.Select(group => group.Places), Is.All.EqualTo(1));
            }
        }

        [TestCase("")]
        [TestCase("0")]
        [TestCase("-4")]
        [TestCase("+4")]
        [TestCase(" 4")]
        [TestCase("4.0")]
        [TestCase("4e0")]
        [TestCase("four")]
        [TestCase("99999999999")]
        public void ANumberThatCannotBeUsedCountsAsNotSaidTest(string places)
        {
            var node = Node(8, places);

            var groups = WitGridTaskAllocator.Allocate(new[] { node }, Tasks(4));

            Assert.That(groups.Single().Places, Is.EqualTo(1));
            Assert.That(Seconds(groups), Is.EqualTo(0.5));
        }

        #endregion

        #region Few Tasks Tests

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(6)]
        public void FewTasksGoToTheFastestPlacesAndNotToTheBiggestNodeTest(int count)
        {
            // By the rate of the whole node the first task went to the big one, where it takes 2.5
            // times as long.
            var big = Node(32, 32);
            var quick = Node(15, 6);

            var groups = WitGridTaskAllocator.Allocate(new[] { big, quick }, Tasks(count));

            Assert.That(CountOf(groups, quick), Is.EqualTo(count));
            Assert.That(Seconds(groups), Is.EqualTo(0.4).Within(1e-6));
        }

        [Test]
        public void ATaskThatWouldWaitGoesToAnEmptyPlaceTest()
        {
            var big = Node(32, 32);
            var quick = Node(9, 6);

            var groups = WitGridTaskAllocator.Allocate(new[] { big, quick }, Tasks(36));

            Assert.That(CountOf(groups, quick), Is.EqualTo(6), "a second and a third for a second round there, a second on the big node");
            Assert.That(CountOf(groups, big), Is.EqualTo(30));
        }

        [Test]
        public void ANodeThatDoesNotMakeTheCallShorterIsLeftOutTest()
        {
            // Four of ten tasks would have to go to the big node and take a second there. So the call
            // takes a second with the quick node and without it.
            var big = Node(32, 32);
            var quick = Node(9, 6);

            var groups = WitGridTaskAllocator.Allocate(new[] { big, quick }, Tasks(10));

            Assert.That(CountOf(groups, big), Is.EqualTo(10));
        }

        [Test]
        public void ATaskMoreThanThePlacesTakesASecondRoundTest()
        {
            var node = Node(4, 4);

            Assert.That(Seconds(WitGridTaskAllocator.Allocate(new[] { node }, Tasks(4))), Is.EqualTo(1));
            Assert.That(Seconds(WitGridTaskAllocator.Allocate(new[] { node }, Tasks(5))), Is.EqualTo(2));
        }

        [Test]
        public void ALongTaskIsNotSharedByThePlacesOfItsNodeTest()
        {
            var node = Node(4, 4);

            var groups = WitGridTaskAllocator.Allocate(new[] { node }, Tasks(3).Append(MakeTask(10)).ToList());

            Assert.That(Seconds(groups), Is.EqualTo(10), "13 units of work on a node of 4 a second, but the longest has one place");
        }

        #endregion

        #region Empty Places Tests

        [TestCase(8.0)]
        [TestCase(7.9)]
        public void OfNodesAsFastAsEachOtherTheEmptierOneIsTakenTest(double second)
        {
            // The rate is that of a full node, and a place beside empty ones is rather faster.
            var nodes = new[] { Node(8, 8), Node(second, 8) };

            var groups = WitGridTaskAllocator.Allocate(nodes, Tasks(4));

            Assert.That(nodes.Select(node => CountOf(groups, node)), Is.EqualTo(new[] { 2, 2 }));
        }

        [Test]
        public void ASlowerNodeIsNotTakenForBeingEmptyTest()
        {
            var fast = Node(8, 8);
            var slow = Node(6, 8);

            var groups = WitGridTaskAllocator.Allocate(new[] { fast, slow }, Tasks(8));

            Assert.That(CountOf(groups, fast), Is.EqualTo(8));
        }

        [Test]
        public void FewTasksAreNotPackedIntoTheNodesThatCouldHoldThemTest()
        {
            // By the longest place alone two nodes would do as well as ten.
            var nodes = Enumerable.Range(0, 14).Select(_ => Node(8, 8)).ToList();

            var groups = WitGridTaskAllocator.Allocate(nodes, Tasks(10));

            Assert.That(groups, Has.Count.EqualTo(10));
            Assert.That(groups.Select(group => group.Count), Is.All.EqualTo(1));
        }

        #endregion

        #region Many Tasks Tests

        [Test]
        public void ManyTasksAreSharedByTheRateOfTheWholeNodesAsBeforeTest()
        {
            var big = Node(32, 32);
            var quick = Node(15, 6);

            var groups = WitGridTaskAllocator.Allocate(new[] { big, quick }, Tasks(4700));

            Assert.That(CountOf(groups, big), Is.EqualTo(3200).Within(32));
            Assert.That(CountOf(groups, quick), Is.EqualTo(1500).Within(32));
        }

        [Test]
        public void APlanIsNoLongerThanTheThresholdsAllowTest()
        {
            var random = new Random(30122026);

            for (int fleet = 0; fleet < RANDOM_FLEETS; fleet++)
            {
                var machines = Enumerable.Range(0, random.Next(1, 10)).Select(_ => (Rate: 0.5 + random.NextDouble() * 50, Places: random.Next(1, 33))).ToArray();
                int tasks = random.Next(1, 400);

                var nodes = machines.Select(machine => Node(machine.Rate, machine.Places)).ToList();
                var groups = WitGridTaskAllocator.Allocate(nodes, Tasks(tasks));

                // Once for a place that is a little slower on an emptier node, once for the nodes left out.
                double limit = Shortest(machines, tasks) * (1 + THRESHOLD) * (1 + THRESHOLD);

                Assert.That(groups.Sum(group => group.Count), Is.EqualTo(tasks), $"fleet {fleet}");
                Assert.That(Seconds(groups), Is.LessThanOrEqualTo(limit + 1e-6), $"fleet {fleet}");
            }
        }

        #endregion

        #region Some Say It Tests

        [Test]
        public void ANodeThatDoesNotSayItIsTakenForOneWithTheSlowestPlacesTest()
        {
            // Silent, with the highest rate of all: it would get every single task as one fast worker.
            var silent = Node(20, null);
            var said = Node(8, 8);
            var quick = Node(2, 1);

            var groups = WitGridTaskAllocator.Allocate(new[] { silent, said, quick }, Tasks(200));

            Assert.That(GroupOf(groups, silent)!.Places, Is.EqualTo(20));
            Assert.That(CountOf(WitGridTaskAllocator.Allocate(new[] { silent, said, quick }, Tasks(1)), quick), Is.EqualTo(1));
        }

        [Test]
        public void ANodeThatWasNotMeasuredSaysNothingTest()
        {
            var untimed = Node(1, "64", iterations: 0);
            var timed = Node(8, 4);

            var groups = WitGridTaskAllocator.Allocate(new[] { untimed, timed }, Tasks(300));

            Assert.That(GroupOf(groups, timed)!.Places, Is.EqualTo(4));
            Assert.That(GroupOf(groups, untimed)!.Places, Is.EqualTo(1));
        }

        [Test]
        public void ANodeThatCannotWorkGetsNothingWhateverItSaysTest()
        {
            var unable = Node(0, 16);
            var able = Node(4, 4);

            var groups = WitGridTaskAllocator.Allocate(new[] { unable, able }, Tasks(100));

            Assert.That(CountOf(groups, unable), Is.Zero);
        }

        #endregion

        #region Limit Tests

        [Test]
        public void ANodeGetsNoMoreTasksThanItsLimitTest()
        {
            var big = Node(80, "8", limit: "8");
            var small = Node(10, "2", limit: "2");

            var full = WitGridTaskAllocator.Allocate([big, small], Tasks(10));
            var few = WitGridTaskAllocator.Allocate([Node(80, "8"), Node(10, "2")], Tasks(10));

            Assert.That((CountOf(full, big), CountOf(full, small)), Is.EqualTo((8, 2)));
            Assert.That(few.Max(group => group.Count), Is.GreaterThan(8), "without a limit the last ones wait for a fast place");
        }

        [Test]
        public void AFastNodeWithOneFreePlaceGetsOneTaskTest()
        {
            var fast = Node(100, "1", limit: "1");
            var slow = Node(3, "3", limit: "3");

            var groups = WitGridTaskAllocator.Allocate([fast, slow], Tasks(4));

            Assert.That((CountOf(groups, fast), CountOf(groups, slow)), Is.EqualTo((1, 3)));
        }

        [Test]
        public void ALimitCountsOnANodeThatSaysNoPlacesTest()
        {
            var old = Node(1000, null, limit: "1");
            var known = Node(10, "2", limit: "2");

            var groups = WitGridTaskAllocator.Allocate([old, known], Tasks(3));

            Assert.That((CountOf(groups, old), CountOf(groups, known)), Is.EqualTo((1, 2)));
        }

        [Test]
        public void TasksNobodyMayTakeAreDealtAllTheSameTest()
        {
            var big = Node(80, "8", limit: "1");
            var small = Node(10, "2", limit: "1");

            var groups = WitGridTaskAllocator.Allocate([big, small], Tasks(20));

            Assert.That(groups.Sum(group => group.Count), Is.EqualTo(20));
            Assert.That(CountOf(groups, big), Is.GreaterThan(CountOf(groups, small)));
        }

        [TestCase("0")]
        [TestCase("-1")]
        [TestCase("many")]
        public void ALimitThatIsNoNumberCountsAsNotSaidTest(string limit)
        {
            var node = Node(80, "8", limit: limit);

            Assert.That(CountOf(WitGridTaskAllocator.Allocate([node, Node(1, "1")], Tasks(8)), node), Is.EqualTo(8));
        }

        #endregion

        #region Copies Tests

        [Test]
        public void CopiesOfAnItemStayOnDifferentNodesTest()
        {
            // The quick node has a place for both copies, and may hold only one.
            var big = Node(32, 32);
            var quick = Node(15, 6);

            var groups = WitGridTaskAllocator.Allocate(new[] { big, quick }, new[] { MakeTask(1, 0), MakeTask(1, 0) });

            Assert.That(CountOf(groups, big), Is.EqualTo(1));
            Assert.That(CountOf(groups, quick), Is.EqualTo(1));
        }

        [Test]
        public void ACopyDoesNotGoToTheEmptierNodeWhenThatHoldsTheItemTest()
        {
            var full = Node(8, 8);
            var empty = Node(80, 80);
            var holders = new Dictionary<int, HashSet<Guid>> { [0] = new() { empty.NodeId } };

            var groups = WitGridTaskAllocator.Allocate(new[] { full, empty }, new[] { MakeTask(1, 0) }, holders);

            Assert.That(CountOf(groups, full), Is.EqualTo(1));
        }

        #endregion

        #region One Task Tests

        [Test]
        public void ForOneTaskTheNodesAreRankedByOnePlaceTest()
        {
            var big = Node(32, 32);
            var bigger = Node(64, 64);
            var quick = Node(15, 6);

            Assert.That(WitGridTaskAllocator.RankForOneTask(new[] { big, quick, bigger }), Is.EqualTo(new[] { quick, bigger, big }));
        }

        [Test]
        public void ForOneTaskTheRankIsThatOfBeforeWhenNobodySaysItTest()
        {
            var nodes = new[] { Node(5, null), Node(0, null), Node(9, null, iterations: 0), Node(30, null), Node(7, null), Node(double.NaN, null) };

            Assert.That(WitGridTaskAllocator.RankForOneTask(nodes), Is.EqualTo(WitGridTaskAllocator.Rank(nodes).Select(entry => entry.Node)));
        }

        #endregion

        #region Group Tests

        [TestCase(0)]
        [TestCase(-1)]
        public void AGroupWithoutAPlaceIsRefusedTest(int places)
        {
            Assert.That(() => new WitGridTaskGroup(Node(1, null), 1, places), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        #endregion
    }
}
