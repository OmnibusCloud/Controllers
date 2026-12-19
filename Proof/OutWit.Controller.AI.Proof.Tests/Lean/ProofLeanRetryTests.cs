using System.Diagnostics;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lean;

/// <summary>
/// A program of the toolchain that the machine ended is run once more: what Lean ends with for the
/// machine (a profile it could not read, an exit or a signal no text gives) and what it does not (a
/// verdict, a cap, a cancel, a program that did not start or was not admitted); a run the machine did
/// not end runs once, one it ended runs once more after the admission's period of reading the machine
/// again, a second such ending is the answer, second runs go one at a time, and a cancel in the pause
/// leaves the first.
/// </summary>
[TestFixture]
public sealed class ProofLeanRetryTests
{
    #region Ending Tests

    [TestCase(nameof(ProofCheckExecution.Crashed), nameof(ProofCheckCause.ProfileNotLoaded), true)]
    [TestCase(nameof(ProofCheckExecution.Crashed), nameof(ProofCheckCause.ExitUnexpected), true)]
    [TestCase(nameof(ProofCheckExecution.Crashed), nameof(ProofCheckCause.Signal), true)]
    [TestCase(nameof(ProofCheckExecution.Crashed), nameof(ProofCheckCause.NotStarted), false)]
    [TestCase(nameof(ProofCheckExecution.Crashed), nameof(ProofCheckCause.NotAdmitted), false)]
    [TestCase(nameof(ProofCheckExecution.Crashed), nameof(ProofCheckCause.OutputUnreadable), false)]
    [TestCase(nameof(ProofCheckExecution.Crashed), nameof(ProofCheckCause.ReportMissing), false)]
    [TestCase(nameof(ProofCheckExecution.Timeout), nameof(ProofCheckCause.None), false)]
    [TestCase(nameof(ProofCheckExecution.Timeout), nameof(ProofCheckCause.ProfileNotLoaded), false)]
    [TestCase(nameof(ProofCheckExecution.MemoryCap), nameof(ProofCheckCause.None), false)]
    [TestCase(nameof(ProofCheckExecution.Cancelled), nameof(ProofCheckCause.None), false)]
    [TestCase(nameof(ProofCheckExecution.Completed), nameof(ProofCheckCause.None), false)]
    public void WhatLeanEndsWithForTheMachineTest(string executionName, string causeName, bool machine)
    {
        var execution = Enum.Parse<ProofCheckExecution>(executionName);
        var cause = Enum.Parse<ProofCheckCause>(causeName);
        var result = new ProofCheckResult { Verdict = ProofCheckVerdict.Undetermined, Execution = execution, Cause = cause };

        Assert.Multiple(() =>
        {
            Assert.That(ProofLeanRetry.IsEndedByMachine(execution, cause), Is.EqualTo(machine));
            Assert.That(ProofLeanRetry.IsEndedByMachine(result), Is.EqualTo(machine));
        });
    }

    #endregion

    #region Run Tests

    [Test]
    public void ARunTheMachineDidNotEndRunsOnceTest()
    {
        var runs = 0;

        var result = ProofLeanRetry.Run(() => ++runs, _ => false, ProofDegreeFake.Roomy(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(1));
            Assert.That(runs, Is.EqualTo(1));
        });
    }

    [Test]
    public void ARunTheMachineEndedRunsOnceMoreAfterThePauseTest()
    {
        var admission = new ProofDegreeFake(ProofDegreeFake.Linux(cores: 4, total: 64, available: 60)).Admission(reread: TimeSpan.FromMilliseconds(200));
        var runs = 0;
        var clock = Stopwatch.StartNew();

        var result = ProofLeanRetry.Run(() => ++runs, value => value == 1, admission, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(2), "the second run's result is the answer");
            Assert.That(runs, Is.EqualTo(ProofLeanRetry.ATTEMPTS));
            Assert.That(clock.Elapsed, Is.GreaterThanOrEqualTo(TimeSpan.FromMilliseconds(150)), "the second run waits the admission's period");
        });
    }

    [Test]
    public void ARunTheMachineEndsTwiceGivesTheSecondEndingTest()
    {
        var runs = 0;

        var result = ProofLeanRetry.Run(() => ++runs, _ => true, ProofDegreeFake.Roomy(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(2));
            Assert.That(runs, Is.EqualTo(2), "no third run");
        });
    }

    [Test]
    public void SecondRunsGoOneAtATimeTest()
    {
        const int PROGRAMS = 4;
        var admission = ProofDegreeFake.Roomy();
        var first = new int[PROGRAMS];
        var running = 0;
        var most = 0;
        var together = 0;
        var gate = new object();

        var results = new int[PROGRAMS];
        Parallel.For(0, PROGRAMS, new ParallelOptions { MaxDegreeOfParallelism = PROGRAMS }, program =>
            results[program] = ProofLeanRetry.Run(() =>
            {
                if (Interlocked.Increment(ref first[program]) == 1)
                {
                    // The first runs end together, as the machine ends them.
                    Interlocked.Increment(ref together);
                    SpinWait.SpinUntil(() => Volatile.Read(ref together) == PROGRAMS, TimeSpan.FromSeconds(10));
                    return 1;
                }

                lock (gate)
                    most = Math.Max(most, ++running);

                Thread.Sleep(100);
                lock (gate)
                    running--;

                return 2;
            }, value => value == 1, admission, CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(results, Is.All.EqualTo(2), "every program gave its second run's result");
            Assert.That(most, Is.EqualTo(1), "no two second runs at once");
        });
    }

    [Test]
    public void ACancelInThePauseLeavesTheFirstResultTest()
    {
        var admission = new ProofDegreeFake(ProofDegreeFake.Linux(cores: 4, total: 64, available: 60)).Admission(reread: TimeSpan.FromSeconds(30));
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var runs = 0;
        var clock = Stopwatch.StartNew();

        var result = ProofLeanRetry.Run(() => ++runs, _ => true, admission, cancel.Token);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(1));
            Assert.That(runs, Is.EqualTo(1));
            Assert.That(clock.Elapsed, Is.LessThan(TimeSpan.FromSeconds(10)), "the cancel ends the pause");
        });
    }

    #endregion
}
