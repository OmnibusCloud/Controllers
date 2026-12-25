using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Tests.Mock;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofDegreeFake;

namespace OutWit.Controller.AI.Proof.Tests.Degree;

/// <summary>
/// The admission of the Lean processes of one controller over a machine whose figures the test
/// sets: two batches asking at once never hold more shares than the figures hold; a share given
/// back lets a waiting request in; a wait ends at a cancel; a machine that can never hold a
/// process is refused in words; a machine that gives its memory back late admits once it has; a
/// reading while shares are out raises the budget only, and only by what the figures hold with
/// those shares counted first; a stale reading is taken again when no share is out; a share given
/// back twice counts once.
/// </summary>
[TestFixture]
public sealed class ProofDegreeAdmissionTests
{
    #region Constants

    private static readonly TimeSpan WAIT = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SHORT = TimeSpan.FromMilliseconds(300);

    #endregion

    #region Fields

    private CancellationTokenSource m_end = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_end = new CancellationTokenSource();
    }

    [TearDown]
    public void TearDown()
    {
        // A request a test left waiting ends with the test.
        m_end.Cancel();
        m_end.Dispose();
    }

    #endregion

    #region Admission Tests

    [Test]
    public void TwoBatchesAskingAtOnceNeverExceedTheFiguresTest()
    {
        // (13.5 - 7.1) / 1.6: four processes at once.
        var machine = new ProofDegreeFake(Linux(cores: 16, total: 15.6, available: 13.5));
        var admission = machine.Admission();
        var holding = 0;
        var most = 0;
        var done = 0;

        void Process()
        {
            using var share = admission.Enter();
            if (!share.IsAdmitted)
                return;

            var now = Interlocked.Increment(ref holding);
            InterlockedMax(ref most, now);
            Thread.Sleep(200);
            Interlocked.Decrement(ref holding);
            Interlocked.Increment(ref done);
        }

        // Two batches of six processes each, each process on a thread of its own, all started at once.
        var threads = Enumerable.Range(0, 12).Select(_ => new Thread(Process) { IsBackground = true }).ToList();
        threads.ForEach(thread => thread.Start());

        Assert.Multiple(() =>
        {
            Assert.That(threads.All(thread => thread.Join(WAIT)), Is.True, "both batches ended");
            Assert.That(done, Is.EqualTo(12));
            Assert.That(most, Is.EqualTo(4), "never more processes at once than the figures hold, and that many");
            Assert.That(admission.Held, Is.Zero);
        });
    }

    [Test]
    public void WhatBeginsWhileOtherWorkHoldsTheMachineHasThePlacesOfTheWholeMachineTest()
    {
        // (13.5 - 7.1) / 1.6: four processes at once. While they run the machine shows what they left.
        var machine = new ProofDegreeFake(Linux(cores: 16, total: 15.6, available: 13.5));
        var admission = machine.Admission();
        var alone = admission.Places();
        var shares = Enumerable.Range(0, 4).Select(_ => admission.Enter()).ToList();
        machine.Machine = Linux(cores: 16, total: 15.6, available: 7.2);

        Assert.Multiple(() =>
        {
            Assert.That(shares.All(share => share.IsAdmitted), Is.True);
            Assert.That(alone, Is.EqualTo(4));
            Assert.That(admission.Ask().Degree, Is.Zero, "nothing fits beside them");
            Assert.That(admission.Places(), Is.EqualTo(4), "and as many places are given: the shares hold the programs back");
        });

        shares.ForEach(share => share.Dispose());
        Assert.That(admission.Places(), Is.Zero, "with nothing of the controller's running, what the machine shows is what it has");
    }

    [Test]
    public void AShareGivenBackAdmitsTheWaitingOneTest()
    {
        var admission = new ProofDegreeFake(Linux(cores: 16, total: 15.6, available: 9.0)).Admission();
        var first = admission.Enter();
        var second = Ask(admission);

        Assert.Multiple(() =>
        {
            Assert.That(first.IsAdmitted, Is.True);
            Assert.That(admission.Budget, Is.EqualTo(1));
            Assert.That(second.Wait(SHORT), Is.False, "the second waits while the machine holds one");
        });

        first.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(Within(second)?.IsAdmitted, Is.True, "the share given back admitted it");
            Assert.That(admission.Held, Is.EqualTo(1));
        });
        Within(second)?.Dispose();
    }

    [Test]
    public void ACancelWhileWaitingEndsTheWaitTest()
    {
        var admission = new ProofDegreeFake(Linux(cores: 16, total: 15.6, available: 9.0)).Admission(TimeSpan.FromMinutes(1));
        using var first = admission.Enter();
        using var cancel = new CancellationTokenSource();
        var second = Task.Run(() => admission.Enter(cancel.Token));

        Assert.That(second.Wait(SHORT), Is.False, "it waits");
        cancel.Cancel();

        Assert.Multiple(() =>
        {
            Assert.That(Within(second)?.Outcome, Is.EqualTo(ProofDegreeShareOutcome.Cancelled), "the cancel ended the wait at once, not at the next reading");
            Assert.That(Within(second)?.Reason, Does.Contain("GiB of memory are available"));
            Assert.That(admission.Held, Is.EqualTo(1), "a cancelled request holds nothing");
        });
    }

    [Test]
    public void AMachineThatCanNeverHoldAProcessIsRefusedInWordsTest()
    {
        var admission = new ProofDegreeFake(Linux(cores: 4, total: 5.0, available: 4.0)).Admission();

        using var share = admission.Enter();

        Assert.Multiple(() =>
        {
            Assert.That(share.Outcome, Is.EqualTo(ProofDegreeShareOutcome.Refused));
            Assert.That(share.Reason, Does.StartWith("this machine cannot run check: it has 5.0 GiB of memory"));
            Assert.That(admission.Held, Is.Zero);
        });
    }

    [Test]
    public void AMachineThatCanHoldOneLaterWaitsAndIsNotRefusedTest()
    {
        var machine = new ProofDegreeFake(Linux(cores: 4, total: 15.6, available: 7.5));
        var admission = machine.Admission();
        var share = Ask(admission);

        Assert.That(share.Wait(SHORT), Is.False, "a machine whose memory is taken now waits; it is not refused");
        machine.Machine = Linux(cores: 4, total: 15.6, available: 12.0);

        Assert.Multiple(() =>
        {
            Assert.That(Within(share)?.IsAdmitted, Is.True, "the figures read again admitted it");
            Assert.That(machine.Reads, Is.GreaterThan(2), "the figures were read again while it waited");
        });
        Within(share)?.Dispose();
    }

    [Test]
    public void AReadingWhileSharesAreOutOnlyRaisesTheBudgetTest()
    {
        // (10.3 - 7.1) / 1.6: two at first.
        var machine = new ProofDegreeFake(Linux(cores: 16, total: 31.3, available: 10.3));
        var admission = machine.Admission();
        using var first = admission.Enter();
        using var second = admission.Enter();
        Assert.That(admission.Budget, Is.EqualTo(2));

        // Something else takes memory: a third request waits, and the two out keep their budget.
        machine.Machine = Linux(cores: 16, total: 31.3, available: 3.0);
        var third = Ask(admission);
        Assert.Multiple(() =>
        {
            Assert.That(third.Wait(SHORT), Is.False);
            Assert.That(admission.Budget, Is.EqualTo(2), "a reading while shares are out does not lower the budget");
        });

        // Memory comes free: the two out are counted first, as if they held nothing yet: (17.5 - 7.1 - 3.2) / 1.6 = 4 more.
        machine.Machine = Linux(cores: 16, total: 31.3, available: 17.5);
        Assert.Multiple(() =>
        {
            Assert.That(Within(third)?.IsAdmitted, Is.True);
            Assert.That(admission.Budget, Is.EqualTo(6));
        });
        Within(third)?.Dispose();
    }

    [Test]
    public void AStaleReadingIsTakenAgainWhenNoShareIsOutTest()
    {
        var machine = new ProofDegreeFake(Linux(cores: 16, total: 31.3, available: 20.0));
        var admission = new ProofDegreeAdmission(machine.Read, reread: TimeSpan.FromMilliseconds(50), stale: TimeSpan.Zero);
        admission.Enter().Dispose();
        Assert.That(admission.Budget, Is.EqualTo(8));

        machine.Machine = Linux(cores: 16, total: 31.3, available: 9.0);
        using var first = admission.Enter();
        var second = Ask(admission);

        Assert.Multiple(() =>
        {
            Assert.That(admission.Budget, Is.EqualTo(1), "a request while no share was out read the figures again");
            Assert.That(second.Wait(SHORT), Is.False, "the machine holds one now");
        });

        first.Dispose();
        Assert.That(Within(second)?.IsAdmitted, Is.True);
        Within(second)?.Dispose();
    }

    [Test]
    public void AFreshReadingIsNotTakenForAShareGivenBackAndAskedForAgainTest()
    {
        var machine = new ProofDegreeFake(Linux(cores: 16, total: 31.3, available: 20.0));
        var admission = machine.Admission();
        admission.Enter().Dispose();
        var reads = machine.Reads;

        // Right after a process ends its memory may not be back yet: the budget read before serves.
        machine.Machine = Linux(cores: 16, total: 31.3, available: 7.0);
        using var again = admission.Enter();

        Assert.Multiple(() =>
        {
            Assert.That(again.IsAdmitted, Is.True);
            Assert.That(machine.Reads, Is.EqualTo(reads));
        });
    }

    [Test]
    public void AShareGivenBackTwiceCountsOnceTest()
    {
        var admission = new ProofDegreeFake(Linux(cores: 16, total: 31.3, available: 20.0)).Admission();
        var first = admission.Enter();
        using var second = admission.Enter();

        first.Dispose();
        first.Dispose();

        Assert.That(admission.Held, Is.EqualTo(1));
    }

    [Test]
    public void AWindowsMachineReturningCommitLateAdmitsOnceItHasTest()
    {
        // Right after other Lean work: 3.6 GiB of commit free; a little later the commit is back.
        var machine = new ProofDegreeFake(Windows(cores: 4, total: 16, available: 12.6, limit: 18.9, charge: 15.3, growth: 0));
        var admission = machine.Admission();
        var share = Ask(admission);

        Assert.That(share.Wait(SHORT), Is.False);
        machine.Machine = Windows(cores: 4, total: 16, available: 12.6, limit: 18.9, charge: 3.9, growth: 29);

        Assert.Multiple(() =>
        {
            Assert.That(Within(share)?.IsAdmitted, Is.True);
            Assert.That(admission.Budget, Is.EqualTo(4));
        });
        Within(share)?.Dispose();
    }

    #endregion

    #region Tools

    /// <summary>A request on a thread of its own, which ends with the test.</summary>
    private Task<ProofDegreeShare> Ask(ProofDegreeAdmission admission)
    {
        var token = m_end.Token;
        return Task.Run(() => admission.Enter(token));
    }

    /// <summary>What a request came to within the wait; null when it has not ended (its result is never waited for beyond).</summary>
    private static ProofDegreeShare? Within(Task<ProofDegreeShare> request)
    {
        return request.Wait(WAIT) ? request.Result : null;
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int seen;
        do
        {
            seen = Volatile.Read(ref target);
            if (value <= seen)
                return;
        }
        while (Interlocked.CompareExchange(ref target, value, seen) != seen);
    }

    #endregion
}
