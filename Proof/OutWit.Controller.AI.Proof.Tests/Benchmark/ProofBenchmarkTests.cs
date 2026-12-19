using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;
using OutWit.Engine.Data.Benchmark;

namespace OutWit.Controller.AI.Proof.Tests.Benchmark;

/// <summary>
/// The benchmark without Lean: what it gives a machine to do, by its degree, and by which path; that a machine that cannot
/// do the work is asked before anything is fetched and says why; that it fails where a package of a run would fail and
/// not where one would succeed; that it ends in its time; and which activities share a measurement. What its rates are
/// worth is <see cref="ProofBenchmarkRateTests"/>'s.
/// </summary>
[TestFixture]
public sealed class ProofBenchmarkTests
{
    #region Constants

    private static readonly int SET = ProofBenchmarkItems.ALL.Count;

    private static readonly int ACCEPTED = ProofBenchmarkItems.ALL.Count(item => item.Verdict == ProofCheckVerdict.Accepted);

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
            Assert.That(ProofBenchmarkItems.ALL.Select(item => ProofChallengeExport.Key(ProofProfilePins.MANIFEST_SHA256, ProofLangSanitizer.Challenge(item.Challenge).Value!, [])), Is.Unique, "a package holds a challenge once");
            Assert.That(SET, Is.EqualTo(ProofBenchmarkCut.PACKAGE), "one whole package");
            Assert.That(ACCEPTED, Is.EqualTo(SET / 2), "half of what a run checks again is accepted, and it is that half that is exported");
            Assert.That(ProofBenchmarkItems.ALL.Select(item => item.Verdict).Distinct(),
                Is.EquivalentTo(new[] { ProofCheckVerdict.Accepted, ProofCheckVerdict.Rejected, ProofCheckVerdict.Incomplete, ProofCheckVerdict.StatementMismatch }), "a machine that accepts everything does not score");
        });
    }

    // The degree, the fewest entries, and the packages: two entries a process, in whole packages from eight on.
    [TestCase(1, 4, "4", TestName = "{m}(half a package at the least)")]
    [TestCase(2, 4, "4")]
    [TestCase(3, 4, "6")]
    [TestCase(4, 4, "8")]
    [TestCase(7, 4, "8 8")]
    [TestCase(14, 4, "8 8 8 8")]
    [TestCase(16, 4, "8 8 8 8")]
    [TestCase(1, 8, "8", TestName = "{m}(an import is a whole package's)")]
    [TestCase(2, 8, "8")]
    [TestCase(7, 8, "8 8")]
    public void AMachineIsGivenTwoEntriesAProcessTest(int degree, int least, string packages)
    {
        Assert.That(string.Join(' ', ProofBenchmarkCut.Of(degree, least)), Is.EqualTo(packages));
    }

    #endregion

    #region Check Tests

    [Test]
    public async Task AMachineOfOneProcessIsMeasuredWithAPackageThroughThePoolTest()
    {
        using var rig = Rig(ProofDegreeFake.Linux(cores: 1, total: 64, available: 60));
        var result = await CheckAsync(rig);

        Assert.Multiple(() =>
        {
            Measured(result, SET, SET, 1);
            Assert.That(rig.Lean.Pools.Single().Degree, Is.EqualTo(1));
            Assert.That(rig.Lean.OwnCaps, Is.Zero, "through the pool, as a package's items");
            Assert.That(rig.Lean.Checks, Is.Empty);
            Assert.That(rig.Lean.Agains, Has.Count.EqualTo(ACCEPTED), "every accepted one once more, for its export");
        });
    }

    [Test]
    public async Task AMachineOfManyIsMeasuredWithSeveralPackagesAsARunsAreCutTest()
    {
        using var rig = Rig(ProofDegreeFake.Linux(cores: 14, total: 64, available: 60));
        var result = await CheckAsync(rig);

        Assert.Multiple(() =>
        {
            Measured(result, 4 * SET, 4 * SET, 14);
            Assert.That(rig.Lean.Checks.Count + rig.Lean.Pools.Count * SET, Is.EqualTo(4 * SET), "each by the path its size and the shares that are left give it");
            Assert.That(rig.Lean.Checks.Select(item => item.HardCap).Concat(rig.Lean.Agains.Select(item => item.HardCap)).Distinct(),
                Is.EqualTo(new[] { TimeSpan.FromSeconds(ProofCheckOptionsRules.DEFAULT_HARD_CAP_SECONDS) }), "under a run's own cap");
        });
    }

    [Test]
    public async Task EachWorkIsMeasuredOnceTest()
    {
        using var rig = Rig();
        var check = await CheckAsync(rig);
        var challenge = await ChallengeAsync(rig);

        Assert.Multiple(async () =>
        {
            Assert.That(await CheckAsync(rig), Is.SameAs(check), "the activities of a project's compiled form are given it");
            Assert.That(await ChallengeAsync(rig), Is.SameAs(challenge));
            Assert.That(challenge, Is.Not.SameAs(check), "an export of a challenge weighs a machine otherwise than a check");
            Assert.That(rig.Lean.Checks, Has.Count.EqualTo(SET));
            Assert.That(rig.Lean.Challenges, Has.Count.EqualTo(SET));
            Assert.That(rig.Node.Measured(ProofNodeWork.Check, TimeSpan.Zero), Is.Null, "and a measurement of long ago serves nobody");
        });
    }

    [Test]
    public async Task AMachineThatCannotHoldTheProfileFetchesNothingAndSaysWhyTest()
    {
        using var rig = Rig(ProofDegreeFake.Linux(cores: 4, total: 5, available: 4));
        var check = await CheckAsync(rig);

        Unmeasured(check, rig.Node.Admission.Ask().Reason);
        Unmeasured(await ChallengeAsync(rig), rig.Node.Admission.Ask().Reason);
        Assert.That(rig.Server.Requests, Is.Empty);
    }

    [Test]
    public async Task AMachineThatJudgesTheSetOtherwiseHasNoRateTest()
    {
        using var rig = Rig();
        rig.Lean.Judge = _ => null;
        Unmeasured(await CheckAsync(rig), ProofBenchmark.WRONG);
        Assert.That(rig.Log.Text, Does.Contain("wrong-sum came to accepted"));

        rig.Lean.Judge = Verdict;
        Assert.That((await CheckAsync(rig)).Iterations, Is.GreaterThan(0), "a failure is not remembered");
    }

    [Test]
    public async Task AnEntryWithoutAnAnswerIsWorkTheMachineDidNotDoTest()
    {
        // A run gives such an entry to another machine: the package is one all the same, and so is the measurement.
        using var late = Rig();
        late.Lean.Judge = index => index == 4 ? ProofNodeLeanFake.Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Timeout) : Verdict(index);
        Measured(await CheckAsync(late), SET - 1, SET, 4);
        Assert.That(late.Log.Text, Does.Contain("omega came to undetermined, timeout"));

        using var lost = Rig();
        lost.Lean.Unexported = index => index == 2;
        Measured(await CheckAsync(lost), SET - 1, SET, 4);

        using var none = Rig();
        none.Lean.Unexported = _ => true;
        Unmeasured(await CheckAsync(none), ProofBenchmark.FAILED);
        Assert.That(none.Log.Text, Does.Contain("nlinarith came to accepted, completed, without an export"), "half of the set is not more than half: nothing it accepts could be confirmed");
    }

    [Test]
    public async Task WhatFailsAPackageFailsTheMeasurementTest()
    {
        using var rig = Rig();
        rig.Free = ProofPackageTask<ProofItemData>.LEAST_DISK - 1;
        Assert.That((await rig.CheckAsync(await rig.ItemsAsync(ProofNodeRig.Items(2)))).FaultMessage, Is.EqualTo(ProofNodeFaults.DISK));
        Unmeasured(await CheckAsync(rig), ProofNodeFaults.DISK);
        Unmeasured(await ChallengeAsync(rig), ProofNodeFaults.DISK);

        using var other = Rig();
        other.Tools.Before = (name, _) => name == "BuildLoop" ? "it failed" : null;
        Unmeasured(await CheckAsync(other), ProofNodeFaults.PROFILE);
    }

    [Test]
    public async Task AMeasurementEndsInItsTimeWithTheRateOfWhatWasFinishedTest()
    {
        // One process: eight items of 20 ms behind an import, then four fresh programs and exporters of 400 ms each: 3.4 s in all.
        using var rig = Rig(ProofDegreeFake.Linux(cores: 1, total: 64, available: 60));
        rig.Lean.Costs = new ProofNodeLeanCosts(Milliseconds(20), Milliseconds(20), Milliseconds(400), Milliseconds(400));
        var result = await new ProofBenchmarkCheck(rig.Node, rig.Logger, TimeSpan.FromSeconds(1.8)).MeasureAsync(rig.In("benchmark"), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Iterations, Is.EqualTo(SET));
            Assert.That(int.Parse(result.Custom![ProofBenchmark.ANSWERED]), Is.InRange(SET - ACCEPTED, SET - 2), "what was not accepted, and the accepted ones whose exports were made");
            Assert.That(result.Rate, Is.LessThan(SET / 1.8), "never as if all of it had been done");
            Assert.That(rig.Lean.Running, Is.Zero);
        });

        // And with nothing finished there is no rate.
        using var slow = Rig(ProofDegreeFake.Linux(cores: 1, total: 64, available: 60));
        slow.Lean.Costs = new ProofNodeLeanCosts(TimeSpan.FromMinutes(1), default, default, default);
        Unmeasured(await new ProofBenchmarkCheck(slow.Node, slow.Logger, TimeSpan.FromSeconds(1)).MeasureAsync(slow.In("benchmark"), CancellationToken.None), ProofBenchmark.SLOW);
    }

    #endregion

    #region Challenge Tests

    [Test]
    public async Task AMachineOfOneProcessIsMeasuredWithFourChallengesTest()
    {
        using var rig = Rig(ProofDegreeFake.Linux(cores: 1, total: 64, available: 60));

        Measured(await ChallengeAsync(rig), 4, 4, 1);
        Assert.That(rig.Lean.Challenges.Select(request => request.Challenge.Name), Is.EquivalentTo(new[] { "bench_nlinarith", "bench_wrong_sum", "bench_sum", "bench_hole" }));
    }

    [Test]
    public async Task AChallengeThatDoesNotElaborateIsAnotherAnswerTest()
    {
        using var rig = Rig();
        rig.Lean.Challenged = request => request.Challenge.Name == "bench_sum" ? ProofNodeLeanFake.Result(ProofCheckVerdict.ChallengeError, error: "unknown constant") : null;

        Unmeasured(await ChallengeAsync(rig), ProofBenchmark.WRONG);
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
            Assert.That(degree, Is.InRange(1, 3));
            Measured(result, Math.Max(4, 2 * degree), Math.Max(4, 2 * degree), degree);
            Assert.That(rig.Lean.Pairs, Is.EqualTo(1));
            Assert.That(rig.Server.Requests, Has.All.Contains("toolchain"));
            Assert.That(rig.Lean.Confirms.Select(request => request.ChallengeExportKey), Has.All.EqualTo(ProofConfirmPolicy.STANDARD.ChallengeExportKey(rig.Lean.Confirms.First().ChallengeKey)));
            Assert.That(rig.Lean.Confirms.Select(request => request.Challenge.Path), Is.Unique, "each reads a challenge's export of its own, as in a run");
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
        var check = new ProofBenchmarkCheck(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark"), cancel.Token);
        var confirm = new ProofBenchmarkConfirm(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-confirm"), cancel.Token);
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
            Assert.That(ProofBenchmark.Rate(0, 8, TimeSpan.FromSeconds(1), 1).Iterations, Is.Zero);
            Assert.That(ProofBenchmark.Rate(9, 8, TimeSpan.FromSeconds(1), 1).Iterations, Is.Zero);
            Assert.That(ProofBenchmark.Rate(8, 8, TimeSpan.Zero, 1).Iterations, Is.Zero);
            Assert.That(ProofBenchmark.Rate(6, 8, TimeSpan.FromSeconds(12), 2).Rate, Is.EqualTo(0.5), "the answered ones, by the clock on the wall");
            Assert.That(ProofBenchmark.Describe(ProofBenchmark.Rate(6, 8, TimeSpan.FromSeconds(12), 2)), Is.EqualTo($"0.5000 {ProofBenchmark.UNIT} at degree 2 (6 of 8 entries answered in 12 s)"));
        });
    }

    #endregion

    #region Tools

    private static ProofNodeRig Rig(ProofDegreeMachine? machine = null)
    {
        var rig = new ProofNodeRig(machine);
        rig.Lean.Judge = Verdict;
        rig.Lean.Challenged = _ => null;
        return rig;
    }

    private static ProofCheckResult? Verdict(int index)
    {
        return ProofNodeLeanFake.Result(ProofBenchmarkItems.ALL[index].Verdict);
    }

    private static TimeSpan Milliseconds(double milliseconds)
    {
        return TimeSpan.FromMilliseconds(milliseconds);
    }

    private static Task<WitBenchmarkResult> CheckAsync(ProofNodeRig rig)
    {
        return new ProofBenchmarkCheck(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-check"), CancellationToken.None);
    }

    private static Task<WitBenchmarkResult> ChallengeAsync(ProofNodeRig rig)
    {
        return new ProofBenchmarkChallenge(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-challenge"), CancellationToken.None);
    }

    private static Task<WitBenchmarkResult> ConfirmAsync(ProofNodeRig rig)
    {
        return new ProofBenchmarkConfirm(rig.Node, rig.Logger).MeasureAsync(rig.In("benchmark-confirm"), CancellationToken.None);
    }

    private static void Measured(WitBenchmarkResult result, int answered, int entries, int degree)
    {
        Assert.Multiple(() =>
        {
            Assert.That(result.Iterations, Is.EqualTo(entries), ProofBenchmark.Describe(result));
            Assert.That(result.Unit, Is.EqualTo(ProofBenchmark.UNIT));
            Assert.That(result.Custom?.GetValueOrDefault(ProofBenchmark.ANSWERED), Is.EqualTo($"{answered}"));
            Assert.That(result.Custom?.GetValueOrDefault(ProofBenchmark.DEGREE), Is.EqualTo($"{degree}"));
            Assert.That(result.Rate, Is.EqualTo(answered / result.Elapsed.TotalSeconds).Within(1e-9));
        });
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
