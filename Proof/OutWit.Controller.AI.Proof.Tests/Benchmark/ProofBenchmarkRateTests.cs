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
/// Four machines as a run of 128 items met them (<see cref="ProofBenchmarkMachine"/>). Lean's programs are stand-ins that
/// take a part of the seconds those machines' programs took in that run, at the machine's own degree: the profile's import
/// of a pooled process, an item in it, a fresh program, an exporter. All else is the node's own code, the turns, the
/// admission, the paths and the exports, for the benchmark's packages as for a run's.
/// </para>
/// <para>
/// What a rate must be is held first without a clock: the stand-ins write down every program that ran, so that the work of
/// an entry of the benchmark stands beside that of an entry of a run's share, and the rate's time beside the time the
/// programs were at work. No load of the machine the tests run on changes either. Then by the clock, coarsely: what
/// another program takes of the machine only adds to a time, so the least of up to three tries is taken.
/// </para>
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ProofBenchmarkRateTests
{
    #region Constants

    /// <summary>How many times faster than a machine's the stand-ins are where no clock is read.</summary>
    private const double UNTIMED = 200;

    /// <summary>The most a rate's time may have beside the work of its programs: its packages' files, on a machine under any load.</summary>
    private static readonly TimeSpan BESIDE = TimeSpan.FromSeconds(5);

    /// <summary>The tries of a measurement by the clock.</summary>
    private const int TRIES = 3;

    private static readonly IReadOnlyList<ProofBenchmarkMachine> MACHINES = ProofBenchmarkMachine.ALL;

    private static readonly IReadOnlyList<string> NAMES = [.. MACHINES.Select(machine => machine.Name)];

    #endregion

    #region SetUp

    /// <summary>Runs every path once, so that no measurement has the time its code took to be compiled.</summary>
    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        foreach (var machine in new[] { MACHINES[0], MACHINES[^1] })
            await MeasureAsync(machine, 10 * UNTIMED);
    }

    #endregion

    #region Work Tests

    /// <summary>
    /// An entry of the benchmark is the work an entry of a run's share is, counted in programs and the machine's seconds of
    /// each; and the rate's time is all the time they were at work, from the first one's start to the last one's end. A
    /// benchmark that leaves out an import, the exports or a package's end, or that stops its clock early, fails here
    /// whatever else the machine does.
    /// </summary>
    [Test]
    public async Task ARateCountsTheWorkOfAnEntryOfARunTest([ValueSource(nameof(NAMES))] string name)
    {
        var machine = Machine(name);
        using var rig = Rig(machine, UNTIMED);
        var check = await new ProofBenchmarkCheck(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-check"), CancellationToken.None);
        var checks = Ran(rig);
        var challenge = await new ProofBenchmarkChallenge(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-challenge"), CancellationToken.None);
        var challenges = Ran(rig);
        var sizes = Sizes(machine.Degree);
        await CheckedAsync(rig, sizes);
        var rechecked = Ran(rig);
        await ExportedAsync(rig, sizes);
        var exported = Ran(rig);

        Assert.Multiple(() =>
        {
            Assert.That(rig.Lean.Most, Is.LessThanOrEqualTo(machine.Degree), "never more at once than the machine holds");
            Holds("a check", check, checks, rechecked);
            Holds("a challenge", challenge, challenges, exported);
        });

        void Holds(string what, WitBenchmarkResult result, IReadOnlyList<ProofNodeLeanUse> benchmark, IReadOnlyList<ProofNodeLeanUse> share)
        {
            var (entry, ofARun) = (machine.Seconds(benchmark) / result.Iterations, machine.Seconds(share) / sizes.Sum());
            TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{machine.Name}: {what} is {entry:F1} s of programs in the benchmark ({Kinds(benchmark)}) and {ofARun:F1} s in a share of a run ({Kinds(share)}): {entry / ofARun:F3}"));
            Assert.That(entry / ofARun, Is.InRange(0.9, 1.1), $"the work of {what}");

            var work = ProofNodeLeanUse.Span(benchmark);
            Assert.That(result.Elapsed, Is.InRange(work, work + BESIDE), $"the time of {what}: all its programs' and nothing else's");
            Assert.That(result.Rate, Is.EqualTo(result.Iterations / result.Elapsed.TotalSeconds).Within(1e-9).Percent, $"the rate of {what}: the entries of that time");
        }
    }

    #endregion

    #region Clock Tests

    /// <summary>
    /// The seconds an entry the rate says, beside those of the share the machine had in that run, by the same code.
    /// </summary>
    [Test]
    public async Task ARateIsWhatAnEntryOfARunTakesTheMachineTest([ValueSource(nameof(NAMES))] string name)
    {
        var machine = Machine(name);
        var least = await MeasureAsync(machine, machine.Faster);
        for (var tries = 1; tries < TRIES && !(IsNear(least.Check, least.Recheck) && IsNear(least.Challenge, least.Exported)); tries++)
            least = least.Least(await MeasureAsync(machine, machine.Faster));

        State(machine.Name, "a check", least.Check, least.Recheck);
        State(machine.Name, "a challenge", least.Challenge, least.Exported);
        Assert.Multiple(() =>
        {
            Assert.That(IsNear(least.Check, least.Recheck), Is.True, "a check");
            Assert.That(IsNear(least.Challenge, least.Exported), Is.True, "a challenge");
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
        var least = await RatesAsync();
        for (var tries = 1; tries < TRIES && !(Off(least).All(off => off is > 0.6 and < 1.7) && Small(least).All(small => small is > 1.4 and < 2.8)); tries++)
            least = [.. least.Zip(await RatesAsync(), (known, again) => (Math.Min(known.Check, again.Check), Math.Min(known.Challenge, again.Challenge)))];

        var fast = MACHINES[0];
        foreach (var (machine, seconds) in MACHINES.Zip(least))
        {
            TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{machine.Name,-7} slower than the fast one: a check {machine.Recheck / fast.Recheck,5:F1} times in the run, {seconds.Check / least[0].Check,5:F1} by its rate, {fast.Old / machine.Old,5:F1} by that of 1.0.4; a challenge {machine.Challenge / fast.Challenge,5:F1}, {seconds.Challenge / least[0].Challenge,5:F1}, {fast.Old / machine.Old,5:F1}"));
        }

        Assert.Multiple(() =>
        {
            Assert.That(Off(least), Is.All.InRange(0.6, 1.7), "each machine against the fast one");
            Assert.That(Small(least), Is.All.InRange(1.4, 2.8), "the two small ones against each other");
        });
    }

    #endregion

    #region Tools

    private static ProofBenchmarkMachine Machine(string name)
    {
        return MACHINES.Single(machine => machine.Name == name);
    }

    /// <summary>A node of the machine's degree whose programs take its seconds.</summary>
    private static ProofNodeRig Rig(ProofBenchmarkMachine machine, double faster)
    {
        var rig = new ProofNodeRig(ProofDegreeFake.Linux(cores: machine.Degree, total: 64, available: 60));
        rig.Lean.Judge = index => ProofNodeLeanFake.Result(ProofBenchmarkItems.ALL[index % ProofBenchmarkItems.ALL.Count].Verdict);
        rig.Lean.Challenged = _ => null;
        rig.Lean.Costs = machine.Costs(faster);
        return rig;
    }

    /// <summary>The programs that ran since the last asking.</summary>
    private static List<ProofNodeLeanUse> Ran(ProofNodeRig rig)
    {
        var ran = new List<ProofNodeLeanUse>();
        while (rig.Lean.Uses.TryDequeue(out var use))
            ran.Add(use);

        return ran;
    }

    private static string Kinds(IEnumerable<ProofNodeLeanUse> uses)
    {
        return string.Join(", ", uses.GroupBy(use => use.Kind).OrderBy(kind => kind.Key).Select(kind => $"{kind.Count()} {kind.Key}"));
    }

    /// <summary>The seconds an entry, in the machine's own time: by the benchmark's two rates, and in a share of a run. On a node of its own: a node remembers its rates.</summary>
    private static async Task<ProofBenchmarkSeconds> MeasureAsync(ProofBenchmarkMachine machine, double faster)
    {
        using var rig = Rig(machine, faster);
        var sizes = Sizes(machine.Degree);
        var (check, challenge) = await RatesAsync(rig);
        return new ProofBenchmarkSeconds(faster * check, faster * await CheckedAsync(rig, sizes), faster * challenge, faster * await ExportedAsync(rig, sizes));
    }

    /// <summary>The seconds an entry by the rates of every machine, in its own time.</summary>
    private static async Task<List<(double Check, double Challenge)>> RatesAsync()
    {
        var seconds = new List<(double Check, double Challenge)>();
        foreach (var machine in MACHINES)
        {
            using var rig = Rig(machine, machine.Faster);
            var (check, challenge) = await RatesAsync(rig);
            seconds.Add((machine.Faster * check, machine.Faster * challenge));
        }

        return seconds;
    }

    private static async Task<(double Check, double Challenge)> RatesAsync(ProofNodeRig rig)
    {
        var check = await new ProofBenchmarkCheck(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-check"), CancellationToken.None);
        var challenge = await new ProofBenchmarkChallenge(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-challenge"), CancellationToken.None);
        return (1 / check.Rate, 1 / challenge.Rate);
    }

    /// <summary>What each machine's seconds against the fast one's are to what they were in the run.</summary>
    private static List<double> Off(IReadOnlyList<(double Check, double Challenge)> seconds)
    {
        return [.. MACHINES.Zip(seconds).SelectMany(entry => new[]
        {
            entry.Second.Check / seconds[0].Check / (entry.First.Recheck / MACHINES[0].Recheck),
            entry.Second.Challenge / seconds[0].Challenge / (entry.First.Challenge / MACHINES[0].Challenge)
        })];
    }

    /// <summary>How many times the last machine's seconds the one before it takes, in either activity.</summary>
    private static List<double> Small(IReadOnlyList<(double Check, double Challenge)> seconds)
    {
        return [seconds[3].Check / seconds[2].Check, seconds[3].Challenge / seconds[2].Challenge];
    }

    private static bool IsNear(double benchmark, double share)
    {
        return benchmark / share is > 0.65 and < 1.55;
    }

    /// <summary>The packages of a machine's share: as many as its degree, two at the least, of eight and nine.</summary>
    private static List<int> Sizes(int degree)
    {
        return [.. Enumerable.Range(0, Math.Max(2, degree)).Select(package => 8 + package % 2)];
    }

    /// <summary>The seconds an entry of a share of re-checks, half of them accepted.</summary>
    private static Task<double> CheckedAsync(ProofNodeRig rig, IReadOnlyList<int> sizes)
    {
        return ShareAsync(sizes, sizes.Select(size => rig.PackageAsync(ProofPackageKind.Items, ProofResultWords.RECHECK, ProofNodeRig.Items(size), item => item.Index)), rig.CheckAsync);
    }

    /// <summary>The seconds an entry of a share of challenges.</summary>
    private static Task<double> ExportedAsync(ProofNodeRig rig, IReadOnlyList<int> sizes)
    {
        return ShareAsync(sizes, sizes.Select(size => rig.PackageAsync(ProofPackageKind.Challenges, ProofResultWords.CHALLENGE_EXPORT, ProofNodeChain.Challenges(ProofNodeRig.Items(size)), entry => entry.Index)),
            rig.ExportAsync);
    }

    private static async Task<double> ShareAsync(IReadOnlyList<int> sizes, IEnumerable<Task<ProofBatchData>> packages, Func<ProofBatchData, CancellationToken, Task<ProofResultBatchData>> work)
    {
        var sent = await Task.WhenAll(packages);
        var watch = Stopwatch.StartNew();
        var answers = await Task.WhenAll(sent.Select(package => Task.Run(() => work(package, CancellationToken.None))));
        Assert.That(answers.Select(answer => answer.FaultCode), Is.All.Empty);
        return watch.Elapsed.TotalSeconds / sizes.Sum();
    }

    private static void State(string machine, string what, double benchmark, double share)
    {
        TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{machine}: {what} {benchmark:F1} s by the benchmark, {share:F1} s in a share of a run ({benchmark / share:F2})"));
    }

    #endregion
}
