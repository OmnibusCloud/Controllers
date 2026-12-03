using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;
using OutWit.Engine.Data.Benchmark;

namespace OutWit.Controller.AI.Proof.Tests.Benchmark;

/// <summary>
/// The benchmark without Lean: a machine that holds the work gets a rate by its degree; one that does not is
/// asked before anything is fetched and says why; a machine that judges the fixed set otherwise than it must
/// be judged has no rate; and one measurement serves both activities that run the profile.
/// </summary>
[TestFixture]
public sealed class ProofBenchmarkTests
{
    #region Constants

    private static readonly int SET = ProofBenchmarkItems.ALL.Count;

    private static readonly int EXPORTED = ProofBenchmarkItems.ALL.Count(item => item.IsExported);

    #endregion

    #region Set Tests

    [Test]
    public void EveryItemOfTheSetIsOneANodeRunsTest()
    {
        var items = ProofBenchmarkItems.ALL.Select((item, index) => ProofCheckItem.Of(new ProofItemData { Index = index, Id = item.Id, Challenge = item.Challenge, Solution = item.Solution }, 200_000)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(items.Select(item => item.Refusal), Has.All.Empty);
            Assert.That(ProofBenchmarkItems.ALL.Select(item => item.Id), Is.Unique);
            Assert.That(ProofBenchmarkItems.ALL.Select(item => item.Verdict).Distinct(), Is.EquivalentTo(new[] { ProofCheckVerdict.Accepted, ProofCheckVerdict.Rejected }), "a machine that accepts everything does not score");
            Assert.That(ProofBenchmarkItems.ALL.Where(item => item.IsExported).Select(item => item.Verdict), Is.EqualTo(new[] { ProofCheckVerdict.Accepted, ProofCheckVerdict.Accepted }));
        });
    }

    #endregion

    #region Check Tests

    [Test]
    public async Task AMachineThatHoldsTheProfileGetsARateByItsDegreeTest()
    {
        using var rig = Rig();
        var result = await CheckAsync(rig);

        Assert.Multiple(() =>
        {
            Assert.That(result.Unit, Is.EqualTo(ProofBenchmark.UNIT));
            Assert.That(result.Iterations, Is.EqualTo(4 * SET), "the set once for each process");
            Assert.That(result.Rate, Is.EqualTo(4 * SET / (ProofNodeLeanFake.SECONDS * (SET + 2 * EXPORTED))).Within(1e-9), "four at once, two seconds a program: an item's, and an export's two");
            Assert.That(result.Custom![ProofBenchmark.DEGREE], Is.EqualTo("4"));
            Assert.That(rig.Lean.Pools.Single().Degree, Is.EqualTo(4));
            Assert.That(rig.Lean.OwnCaps, Is.Zero, "through the pool, as a package's items");
            Assert.That(rig.Lean.Agains, Has.Count.EqualTo(4 * EXPORTED));
            Assert.That(ProofBenchmark.Describe(result), Does.Contain(ProofBenchmark.UNIT).And.Contain("degree 4"));
        });
    }

    [Test]
    public async Task TheSecondActivityOfTheProfileIsGivenTheFirstOnesRateTest()
    {
        using var rig = Rig();
        var first = await CheckAsync(rig);
        var second = await CheckAsync(rig);

        Assert.Multiple(() =>
        {
            Assert.That(second, Is.SameAs(first));
            Assert.That(rig.Lean.Pools, Has.Count.EqualTo(1));
            Assert.That(rig.Node.Measured(TimeSpan.Zero), Is.Null, "and a measurement of long ago serves nobody");
        });
    }

    [Test]
    public async Task AMachineThatCannotHoldTheProfileFetchesNothingAndSaysWhyTest()
    {
        using var rig = Rig(ProofDegreeFake.Linux(cores: 4, total: 5, available: 4));
        var result = await CheckAsync(rig);

        Unmeasured(result);
        Assert.Multiple(() =>
        {
            Assert.That(result.Custom![ProofBenchmark.REASON], Is.EqualTo(rig.Node.Admission.Ask().Reason));
            Assert.That(rig.Server.Requests, Is.Empty);
        });
    }

    [Test]
    public async Task AMachineThatJudgesTheSetOtherwiseHasNoRateTest()
    {
        using var rig = Rig();
        rig.Lean.Judge = _ => null;
        var everything = await CheckAsync(rig);
        Unmeasured(everything, ProofBenchmark.WRONG);
        Assert.That(rig.Log.Text, Does.Contain("false-inequality"));

        rig.Lean.Judge = index => index % SET == 2 ? ProofNodeLeanFake.Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Timeout) : Verdict(index);
        Unmeasured(await CheckAsync(rig), ProofBenchmark.FAILED);

        rig.Lean.Judge = Verdict;
        Assert.That((await CheckAsync(rig)).Iterations, Is.GreaterThan(0), "a failure is not remembered");
    }

    [Test]
    public async Task AMachineThatDoesNotExportHasNoRateTest()
    {
        using var rig = Rig();
        rig.Lean.Unexported = index => index == 2;

        Unmeasured(await CheckAsync(rig), ProofBenchmark.FAILED);
    }

    [Test]
    public async Task AProfileThatCannotBeHadIsNoRateTest()
    {
        using var rig = Rig();
        rig.Tools.Before = (name, _) => name == "BuildLoop" ? "it failed" : null;

        Unmeasured(await CheckAsync(rig), ProofNodeFaults.PROFILE);
    }

    #endregion

    #region Confirm Tests

    [Test]
    public async Task ASmallMachineMeasuresItsConfirmationsWithTheToolchainAloneTest()
    {
        using var rig = Rig(ProofDegreeFake.Linux(cores: 4, total: 5, available: 4));
        var degree = rig.Node.Admission.Ask(ProofConfirmRequest.LEAST_SHARE).Degree;
        var result = await ConfirmAsync(rig);

        Assert.Multiple(() =>
        {
            Assert.That(degree, Is.GreaterThan(0));
            Assert.That(result.Iterations, Is.EqualTo(degree * ProofBenchmarkConfirm.ROUNDS));
            Assert.That(result.Rate, Is.EqualTo(degree / ProofNodeLeanFake.SECONDS).Within(1e-9));
            Assert.That(rig.Lean.Pairs, Is.EqualTo(1));
            Assert.That(rig.Server.Requests, Has.All.Contains("toolchain"));
            Assert.That(rig.Lean.Confirms.Select(request => request.ChallengeExportKey), Has.All.EqualTo(ProofConfirmPolicy.STANDARD.ChallengeExportKey(rig.Lean.Confirms.First().ChallengeKey)));
        });
    }

    [Test]
    public async Task AMachineThatCannotHoldAComparatorFetchesNothingTest()
    {
        using var rig = Rig(ProofDegreeFake.Linux(cores: 4, total: 2, available: 1));
        Unmeasured(await ConfirmAsync(rig));
        Assert.That(rig.Server.Requests, Is.Empty);
    }

    [Test]
    public async Task APairThatIsNotConfirmedOrNotMadeIsNoRateTest()
    {
        using var rig = Rig();
        rig.Lean.Confirmation = request => ProofNodeLeanFake.Confirmed(request, ProofResultWords.STATEMENT_MISMATCH, ProofResultWords.COMPLETED);
        Unmeasured(await ConfirmAsync(rig), ProofBenchmark.WRONG);

        rig.Lean.Confirmation = request => ProofNodeLeanFake.Confirmed(request, ProofResultWords.UNDETERMINED, ProofResultWords.CRASHED);
        Unmeasured(await ConfirmAsync(rig), ProofBenchmark.FAILED);

        rig.Lean.PairProblem = "the solution: it did not compile";
        Unmeasured(await ConfirmAsync(rig), ProofBenchmark.FAILED);
        Assert.That(rig.Log.Text, Does.Contain("it did not compile"));
    }

    [Test]
    public async Task ACancelEndsAMeasurementTest()
    {
        using var rig = Rig();
        rig.Lean.Hold = true;
        using var cancel = new CancellationTokenSource();
        var check = ProofBenchmarkCheck.MeasureAsync(rig.Node, rig.In("benchmark"), rig.Logger, cancel.Token);
        var confirm = ProofBenchmarkConfirm.MeasureAsync(rig.Node, rig.In("benchmark-confirm"), rig.Logger, cancel.Token);
        Assert.That(await rig.Lean.Started.WaitAsync(TimeSpan.FromSeconds(30)), Is.True);
        await cancel.CancelAsync();

        Assert.That(async () => await check.WaitAsync(TimeSpan.FromSeconds(10)), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(async () => await confirm.WaitAsync(TimeSpan.FromSeconds(10)), Throws.InstanceOf<OperationCanceledException>());
        Assert.That(rig.Lean.Running, Is.Zero);
    }

    #endregion

    #region Rate Tests

    [Test]
    public void ARateOfNothingIsNoRateTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofBenchmark.Rate(0, 1, 1, TimeSpan.Zero).Iterations, Is.Zero);
            Assert.That(ProofBenchmark.Rate(1, 0, 1, TimeSpan.Zero).Iterations, Is.Zero);
            Assert.That(ProofBenchmark.Rate(1, double.NaN, 1, TimeSpan.Zero).Iterations, Is.Zero);
            Assert.That(ProofBenchmark.Rate(12, 6, 2, TimeSpan.FromSeconds(9)).Rate, Is.EqualTo(4));
        });
    }

    #endregion

    #region Tools

    private static ProofNodeRig Rig(ProofDegreeMachine? machine = null)
    {
        var rig = new ProofNodeRig(machine);
        rig.Lean.Judge = Verdict;
        return rig;
    }

    private static ProofCheckResult? Verdict(int index)
    {
        return ProofNodeLeanFake.Result(ProofBenchmarkItems.ALL[index % SET].Verdict);
    }

    private static Task<WitBenchmarkResult> CheckAsync(ProofNodeRig rig)
    {
        return ProofBenchmarkCheck.MeasureAsync(rig.Node, rig.In("benchmark"), rig.Logger, CancellationToken.None);
    }

    private static Task<WitBenchmarkResult> ConfirmAsync(ProofNodeRig rig)
    {
        return ProofBenchmarkConfirm.MeasureAsync(rig.Node, rig.In("benchmark"), rig.Logger, CancellationToken.None);
    }

    private static void Unmeasured(WitBenchmarkResult result, string? reason = null)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.Iterations, Is.Zero, "what the planner takes as not measured");
            Assert.That(result.Rate, Is.EqualTo(WitBenchmarkResult.Default.Rate));
            Assert.That(result.Unit, Is.EqualTo(ProofBenchmark.UNIT));
            Assert.That(result.Custom![ProofBenchmark.REASON], reason == null ? Is.Not.Empty : Is.EqualTo(reason));
            Assert.That(ProofBenchmark.Describe(result), Does.StartWith("not measured: "));
        });
    }

    #endregion
}
