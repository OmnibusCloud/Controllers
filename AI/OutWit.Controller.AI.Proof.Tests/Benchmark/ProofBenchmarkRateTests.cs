using System.Diagnostics;
using System.Globalization;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;
using OutWit.Engine.Data.Benchmark;

namespace OutWit.Controller.AI.Proof.Tests.Benchmark;

/// <summary>
/// Whether a machine's rate says what it does in a run. Grid deals a fan-out once by the rates, so a rate that is too
/// good makes its machine the last one of every fan-out.
/// <para>
/// Four machines as a run of 128 items met them: one of fourteen processes, one of seven, and two small ones of two and of
/// one. Lean's programs are stand-ins that take a fiftieth of the seconds those machines' programs took in that run, at the
/// machine's own degree: the profile's import of a pooled process, an item in it, a fresh program, an exporter. All
/// else is the node's own code, the turns, the admission, the paths and the exports, for the benchmark's packages as for
/// a run's. So a rate can be held to two things: to the seconds an entry of the same machine's share, worked on here,
/// and to what the fleet took for an entry.
/// </para>
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofBenchmarkRateTests
{
    #region Constants

    /// <summary>How many times faster than a machine's the stand-ins are.</summary>
    private const double FASTER = 50;

    /// <summary>
    /// The machines: the degree; a pooled import, an item, a fresh program and an exporter, in seconds; what the fleet took
    /// for a re-checked entry and for a challenge, its share's seconds over its entries, the mean of two runs; and the rate
    /// the benchmark of 1.0.4 gave it, for both.
    /// </summary>
    private static readonly Machine[] MACHINES =
    [
        new("fast", 14, 2.5, 0.2, 8.8, 4.3, 1.31, 1.45, 4.811),
        new("middle", 7, 27, 0.9, 30.2, 16, 6.63, 8.02, 0.946),
        new("slow-1", 2, 19, 0.75, 19.5, 15.3, 13.8, 17.6, 0.293),
        new("slow-2", 1, 19, 1, 21, 16, 29.0, 37.3, 0.262)
    ];

    #endregion

    #region Rate Tests

    /// <summary>
    /// The seconds an entry the rate says, beside those of the share the machine had in that run, by the same code.
    /// </summary>
    [Test]
    public async Task ARateIsWhatAnEntryOfARunTakesTheMachineTest([ValueSource(nameof(MACHINES))] Machine machine)
    {
        using var rig = Rig(machine);
        var check = 1 / (await new ProofBenchmarkCheck(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-check"), CancellationToken.None)).Rate;
        var challenge = 1 / (await new ProofBenchmarkChallenge(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-challenge"), CancellationToken.None)).Rate;
        var rechecks = await CheckedAsync(rig, machine.Degree);
        var challenges = await ExportedAsync(rig, machine.Degree);

        State(machine.Name, "a check", check, rechecks);
        State(machine.Name, "a challenge", challenge, challenges);
        Assert.Multiple(() =>
        {
            Assert.That(check / rechecks, Is.InRange(0.65, 1.55));
            Assert.That(challenge / challenges, Is.InRange(0.65, 1.55));
        });
    }

    /// <summary>
    /// What Grid reads of the rates, one machine against another, beside what the fleet took: each machine's part of the
    /// fastest one's rate is its part of that machine's throughput to a factor of 1.7, in either activity. And the two small
    /// machines, which end a fan-out, stand to each other as they did: the one took twice the other's time for an entry,
    /// where the rates of 1.0.4, one for both activities, had them nearly alike (0.293 and 0.262).
    /// </summary>
    [Test]
    public async Task TheRatesStandToEachOtherAsTheMachinesDidInARunTest()
    {
        var rates = new List<(double Check, double Challenge)>();
        foreach (var machine in MACHINES)
        {
            using var rig = Rig(machine);
            rates.Add(((await new ProofBenchmarkCheck(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-check"), CancellationToken.None)).Rate,
                (await new ProofBenchmarkChallenge(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-challenge"), CancellationToken.None)).Rate));
        }

        var fast = MACHINES[0];
        var off = MACHINES.Zip(rates, (machine, rate) =>
        {
            var check = (Run: machine.Recheck / fast.Recheck, New: rates[0].Check / rate.Check);
            var challenge = (Run: machine.Challenge / fast.Challenge, New: rates[0].Challenge / rate.Challenge);
            var old = fast.Old / machine.Old;
            TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{machine.Name,-7} slower than the fast one: a check {check.Run,5:F1} times in the run, {check.New,5:F1} by its rate, {old,5:F1} by that of 1.0.4; a challenge {challenge.Run,5:F1}, {challenge.New,5:F1}, {old,5:F1}"));
            return new[] { check.New / check.Run, challenge.New / challenge.Run };
        }).SelectMany(ratios => ratios).ToList();

        var small = (Check: rates[2].Check / rates[3].Check, Challenge: rates[2].Challenge / rates[3].Challenge);
        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"the two small ones: a check {MACHINES[3].Recheck / MACHINES[2].Recheck:F1} times in the run, {small.Check:F1} by the rates; a challenge {MACHINES[3].Challenge / MACHINES[2].Challenge:F1}, {small.Challenge:F1}; by those of 1.0.4 {MACHINES[2].Old / MACHINES[3].Old:F1}"));
        Assert.Multiple(() =>
        {
            Assert.That(off, Is.All.InRange(0.6, 1.7));
            Assert.That(small.Check, Is.InRange(1.4, 2.8));
            Assert.That(small.Challenge, Is.InRange(1.4, 2.8));
        });
    }

    #endregion

    #region Tools

    /// <summary>A node of the machine's degree whose programs take its seconds.</summary>
    private static ProofNodeRig Rig(Machine machine)
    {
        var rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: machine.Degree, total: 64, available: 60));
        rig.Lean.Judge = index => ProofNodeLeanFake.Result(ProofBenchmarkItems.ALL[index % ProofBenchmarkItems.ALL.Count].Verdict);
        rig.Lean.Challenged = _ => null;
        rig.Lean.Costs = new ProofNodeLeanCosts(Of(machine.Import), Of(machine.Item), Of(machine.Fresh), Of(machine.Export));
        return rig;
    }

    private static TimeSpan Of(double seconds)
    {
        return TimeSpan.FromSeconds(seconds / FASTER);
    }

    /// <summary>The seconds an entry of a share of re-checks, half of them accepted: as many packages as the machine's degree, two at the least, of eight and nine.</summary>
    private static async Task<double> CheckedAsync(ProofNodeRig rig, int degree)
    {
        return await ShareAsync(rig, degree, sizes => sizes.Select(size => rig.PackageAsync(ProofPackageKind.Items, ProofResultWords.RECHECK, ProofNodeRig.Items(size), item => item.Index)),
            rig.CheckAsync);
    }

    /// <summary>The seconds an entry of a share of challenges.</summary>
    private static async Task<double> ExportedAsync(ProofNodeRig rig, int degree)
    {
        return await ShareAsync(rig, degree, sizes => sizes.Select(size => rig.PackageAsync(ProofPackageKind.Challenges, ProofResultWords.CHALLENGE_EXPORT, ProofNodeChain.Challenges(ProofNodeRig.Items(size)), entry => entry.Index)),
            rig.ExportAsync);
    }

    private static async Task<double> ShareAsync(ProofNodeRig rig, int degree, Func<IEnumerable<int>, IEnumerable<Task<ProofBatchData>>> packages, Func<ProofBatchData, CancellationToken, Task<ProofResultBatchData>> work)
    {
        var sizes = Enumerable.Range(0, Math.Max(2, degree)).Select(package => 8 + package % 2).ToList();
        var sent = await Task.WhenAll(packages(sizes));
        var watch = Stopwatch.StartNew();
        var answers = await Task.WhenAll(sent.Select(package => Task.Run(() => work(package, CancellationToken.None))));
        Assert.That(answers.Select(answer => answer.FaultCode), Is.All.Empty);
        return watch.Elapsed.TotalSeconds / sizes.Sum();
    }

    private static void State(string machine, string what, double benchmark, double share)
    {
        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{machine}: {what} {benchmark * FASTER:F1} s by the benchmark, {share * FASTER:F1} s in a share of a run ({benchmark / share:F2})"));
    }

    #endregion

    #region Types

    /// <summary>A machine of a measured run.</summary>
    public sealed record Machine(string Name, int Degree, double Import, double Item, double Fresh, double Export, double Recheck, double Challenge, double Old)
    {
        /// <summary>Its name, for the test's.</summary>
        public override string ToString()
        {
            return Name;
        }
    }

    #endregion
}
