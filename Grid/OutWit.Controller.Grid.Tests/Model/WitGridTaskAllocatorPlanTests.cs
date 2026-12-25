using System;
using System.Collections.Generic;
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
    /// What a plan promises whatever the fleet and the numbers it is made of: leaving machines out
    /// costs no more than the threshold in all, an estimate or a rate that is no number harms nobody,
    /// and a plan is made for a call of any length, from nanoseconds to centuries.
    /// </summary>
    [TestFixture]
    public class WitGridTaskAllocatorPlanTests
    {
        #region Constants

        private const double THRESHOLD = 0.02;

        private const double ROUNDING = 1e-9;

        private static readonly TestCaseData[] FLEETS =
        {
            Fleet("14 equal", 14, (14, 10)),
            Fleet("2 fast, 12 slow", 13, (2, 100), (12, 3)),
            Fleet("4 fast, 20 slow", 22, (4, 50), (20, 2)),
            Fleet("1 fast, 3 half as fast, 10 slow", 14, (1, 100), (3, 50), (10, 10)),
            Fleet("60 equal", 59, (60, 10)),
            Fleet("100 equal", 99, (100, 10))
        };

        #endregion

        #region Tools

        private static TestCaseData Fleet(string name, int used, params (int Count, double Rate)[] parts)
        {
            double[] rates = parts.SelectMany(part => Enumerable.Repeat(part.Rate, part.Count)).ToArray();

            return new TestCaseData(rates, used).SetArgDisplayNames(name);
        }

        private static IWitEngineActivityNode Measured(double rate)
        {
            return new MockActivityNode(new WitBenchmarkResult { Rate = rate, Iterations = 3 });
        }

        private static IWitEngineActivityNode NotMeasured(double rate)
        {
            return new MockActivityNode(new WitBenchmarkResult { Rate = rate, Iterations = 0 });
        }

        private static List<WitGridTask> Tasks(int count, double work)
        {
            return Enumerable.Range(0, count).Select(_ => MakeTask(work)).ToList();
        }

        private static WitGridTask MakeTask(double work)
        {
            return new WitGridTask
            {
                Work = work,
                Variables = new WitVariableCollection(),
                Activity = new WitActivitySpecialTrace { Message = (WitReference)"obj" }
            };
        }

        private static double Seconds(IEnumerable<WitGridTaskGroup> groups)
        {
            return groups.Max(group => group.TotalWork / group.Rate);
        }

        /// <summary>
        /// How long the tasks take when every machine may be used: the plan before any machine is left
        /// out, made here a second time and on its own.
        /// </summary>
        private static double SecondsWithAll(double[] rates, int tasks, double work)
        {
            var done = new double[rates.Length];

            for (int task = 0; task < tasks; task++)
            {
                int best = 0;
                for (int machine = 1; machine < rates.Length; machine++)
                {
                    if ((done[machine] + work) / rates[machine] < (done[best] + work) / rates[best])
                        best = machine;
                }

                done[best] += work;
            }

            return rates.Select((rate, machine) => done[machine] / rate).Max();
        }

        private static int CountOf(IReadOnlyList<WitGridTaskGroup> groups, IWitEngineActivityNode node)
        {
            return groups.SingleOrDefault(group => group.Node.NodeId == node.NodeId)?.Count ?? 0;
        }

        #endregion

        #region Machines Left Out Tests

        [TestCaseSource(nameof(FLEETS))]
        public void LeavingMachinesOutCostsNoMoreThanTheThresholdInAllTest(double[] rates, int used)
        {
            // Up to 1.1.1 every smaller plan was compared with the one just taken, so each machine left
            // out could cost another 2 %: 100 equal machines were planned as 50, for twice the time.
            var nodes = rates.Select(Measured).ToList();

            var groups = WitGridTaskAllocator.Allocate(nodes, Tasks(20_000, 1));

            Assert.That(groups.Sum(group => group.Count), Is.EqualTo(20_000));
            Assert.That(Seconds(groups), Is.LessThanOrEqualTo(SecondsWithAll(rates, 20_000, 1) * (1 + THRESHOLD) + ROUNDING));
            Assert.That(groups, Has.Count.EqualTo(used));
        }

        [Test]
        public void AMachineThatWouldHardlyHelpIsStillLeftOutTest()
        {
            var fast = Measured(1000);
            var slow = Measured(1);

            var groups = WitGridTaskAllocator.Allocate(new[] { fast, slow }, Tasks(10_000, 1));

            Assert.That(groups, Has.Count.EqualTo(1), "the second machine would save a thousandth of the time");
            Assert.That(groups[0].Node, Is.SameAs(fast));
        }

        #endregion

        #region Length Tests

        [Test]
        public void APlanOfCenturiesIsStillAPlanTest()
        {
            // 200 large frames on two machines nobody has timed: more seconds than a TimeSpan holds.
            // The plan failed the job with an OverflowException, though the seconds are only an estimate.
            var first = NotMeasured(1);
            var second = NotMeasured(1);

            var groups = WitGridTaskAllocator.Allocate(new[] { first, second }, Tasks(200, 3840.0 * 2160 * 4096 * 4));

            Assert.That(CountOf(groups, first), Is.EqualTo(100));
            Assert.That(CountOf(groups, second), Is.EqualTo(100));
            Assert.That(groups.Select(group => group.Eta), Is.All.EqualTo(TimeSpan.MaxValue), "the longest time there is");
        }

        [Test]
        public void ACallOfLessThanATickIsSharedLikeALongOneTest()
        {
            // The estimate of an activity that gives none is 1, and a rate can be a billion a second. Every
            // plan then lasted 0 ticks of a TimeSpan, no plan was longer than another, and the machines
            // were left out down to the last one.
            var nodes = new[] { Measured(1e9), Measured(1e9), Measured(1e9), Measured(1e9) };

            var groups = WitGridTaskAllocator.Allocate(nodes, Tasks(40, 1));

            Assert.That(groups.Select(group => group.Count), Is.EqualTo(new[] { 10, 10, 10, 10 }));
        }

        #endregion

        #region Estimate Tests

        [Test]
        public void ACallWithoutAnyEstimateIsSharedByTheCountOfItsTasksTest()
        {
            // With no work to compare, every task went to the fastest machine.
            var nodes = new[] { Measured(3), Measured(2), Measured(1) };

            var groups = WitGridTaskAllocator.Allocate(nodes, Tasks(60, 0));

            Assert.That(groups.Select(group => group.Count), Is.EqualTo(new[] { 30, 20, 10 }));
            Assert.That(groups.Select(group => group.TotalWork), Is.All.Zero, "the work is what the tasks say");
        }

        [Test]
        public void ATaskWithoutWorkBesideOthersCostsNothingAsBeforeTest()
        {
            var fast = Measured(2);
            var slow = Measured(1);

            var groups = WitGridTaskAllocator.Allocate(new[] { fast, slow }, Tasks(6, 10).Concat(Tasks(3, 0)).ToList());

            Assert.That(Seconds(groups), Is.EqualTo(20));
            Assert.That(groups.Sum(group => group.Count), Is.EqualTo(9));
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void AnEstimateThatIsNoNumberCountsAsTheLongestTaskOfTheCallTest(double work)
        {
            var nodes = new[] { Measured(1), Measured(1), Measured(1) };

            var groups = WitGridTaskAllocator.Allocate(nodes, Tasks(5, 10).Append(MakeTask(work)).ToList());

            Assert.That(groups.Select(group => group.Count), Is.EqualTo(new[] { 2, 2, 2 }));
        }

        #endregion

        #region Rate Tests

        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NaN)]
        public void ARateThatIsNoNumberCountsAsNotMeasuredTest(double rate)
        {
            // A machine that reported an infinite rate got every task of every call; one that reported
            // none at all failed the plan.
            var broken = Measured(rate);
            var fast = Measured(2);
            var slow = Measured(1);

            var ranked = WitGridTaskAllocator.Rank(new[] { broken, slow, fast });

            Assert.That(ranked.Select(entry => entry.Node), Is.EqualTo(new[] { fast, slow, broken }));
            Assert.That(ranked.Select(entry => entry.Rate), Is.EqualTo(new[] { 2.0, 1.0, 1.0 }), "it is planned as the slowest measured one");

            var groups = WitGridTaskAllocator.Allocate(new[] { broken, slow, fast }, Tasks(40, 1));

            Assert.That(CountOf(groups, fast), Is.EqualTo(20));
            Assert.That(CountOf(groups, slow), Is.EqualTo(10));
            Assert.That(CountOf(groups, broken), Is.EqualTo(10));
        }

        [Test]
        public void WithoutAnyUsableRateTheMachinesAreEqualTest()
        {
            var nodes = new[] { Measured(double.NaN), Measured(double.PositiveInfinity) };

            var groups = WitGridTaskAllocator.Allocate(nodes, Tasks(10, 1));

            Assert.That(groups.Select(group => group.Count), Is.EqualTo(new[] { 5, 5 }));
        }

        [TestCase(0)]
        [TestCase(3)]
        public void AMachineWithARateOfZeroGetsNothingWhileAnotherCanWorkTest(long iterations)
        {
            // A benchmark that cannot run says zero: the machine lacks what the activity needs. It must
            // not be taken for one that nobody has timed yet.
            var unable = new MockActivityNode(new WitBenchmarkResult { Rate = 0, Iterations = iterations });
            var able = Measured(1);
            var untimed = NotMeasured(1);

            var groups = WitGridTaskAllocator.Allocate(new IWitEngineActivityNode[] { unable, able, untimed }, Tasks(100, 1));

            Assert.That(CountOf(groups, unable), Is.Zero);
            Assert.That(CountOf(groups, able), Is.EqualTo(50));
            Assert.That(CountOf(groups, untimed), Is.EqualTo(50), "the slowest measured rate is the slowest of those that can work");
        }

        #endregion
    }
}
