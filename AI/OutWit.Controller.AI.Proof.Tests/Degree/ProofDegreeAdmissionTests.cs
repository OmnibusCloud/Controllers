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
            Assert.That(share.IsAdmitted, Is.True, share.Reason);
            var now = Interlocked.Increment(ref holding);
            InterlockedMax(ref most, now);
            Thread.Sleep(40);
            Interlocked.Decrement(ref holding);
            Interlocked.Increment(ref done);
        }

        // Two batches of six processes each, each batch six at once, both at the same time.
        var batches = Enumerable.Range(0, 2).Select(_ => Task.Run(() => Parallel.For(0, 6, new ParallelOptions { MaxDegreeOfParallelism = 6 }, _ => Process()))).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(Task.WaitAll(batches, WAIT), Is.True, "both batches ended");
            Assert.That(done, Is.EqualTo(12));
            Assert.That(most, Is.EqualTo(4), "never more processes at once than the figures hold, and that many");
            Assert.That(admission.Held, Is.Zero);
        });
    }

    [Test]
    public void AShareGivenBackAdmitsTheWaitingOneTest()
    {
        var admission = new ProofDegreeFake(Linux(cores: 16, total: 15.6, available: 9.0)).Admission();
        var first = admission.Enter();
        var second = Task.Run(() => admission.Enter());

        Assert.Multiple(() =>
        {
            Assert.That(first.IsAdmitted, Is.True);
            Assert.That(admission.Budget, Is.EqualTo(1));
            Assert.That(second.Wait(SHORT), Is.False, "the second waits while the machine holds one");
        });

        first.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(second.Wait(WAIT), Is.True, "the share given back admitted it");
            Assert.That(second.Result.IsAdmitted, Is.True);
            Assert.That(admission.Held, Is.EqualTo(1));
        });
        second.Result.Dispose();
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
            Assert.That(second.Wait(WAIT), Is.True, "the cancel ended the wait at once, not at the next reading");
            Assert.That(second.Result.Outcome, Is.EqualTo(ProofDegreeShareOutcome.Cancelled));
            Assert.That(second.Result.Reason, Does.Contain("GiB of memory are available"));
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
        var share = Task.Run(() => admission.Enter());

        Assert.That(share.Wait(SHORT), Is.False, "a machine whose memory is taken now waits; it is not refused");
        machine.Machine = Linux(cores: 4, total: 15.6, available: 12.0);

        Assert.Multiple(() =>
        {
            Assert.That(share.Wait(WAIT), Is.True, "the figures read again admitted it");
            Assert.That(share.Result.IsAdmitted, Is.True);
            Assert.That(machine.Reads, Is.GreaterThan(2), "the figures were read again while it waited");
        });
        share.Result.Dispose();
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
        var third = Task.Run(() => admission.Enter());
        Assert.Multiple(() =>
        {
            Assert.That(third.Wait(SHORT), Is.False);
            Assert.That(admission.Budget, Is.EqualTo(2), "a reading while shares are out does not lower the budget");
        });

        // Memory comes free: the two out are counted first, as if they held nothing yet: (17.5 - 7.1 - 3.2) / 1.6 = 4 more.
        machine.Machine = Linux(cores: 16, total: 31.3, available: 17.5);
        Assert.Multiple(() =>
        {
            Assert.That(third.Wait(WAIT), Is.True);
            Assert.That(third.Result.IsAdmitted, Is.True);
            Assert.That(admission.Budget, Is.EqualTo(6));
        });
        third.Result.Dispose();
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
        var second = Task.Run(() => admission.Enter());

        Assert.Multiple(() =>
        {
            Assert.That(admission.Budget, Is.EqualTo(1), "a request while no share was out read the figures again");
            Assert.That(second.Wait(SHORT), Is.False, "the machine holds one now");
        });

        first.Dispose();
        Assert.That(second.Wait(WAIT), Is.True);
        second.Result.Dispose();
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
        var share = Task.Run(() => admission.Enter());

        Assert.That(share.Wait(SHORT), Is.False);
        machine.Machine = Windows(cores: 4, total: 16, available: 12.6, limit: 18.9, charge: 3.9, growth: 29);

        Assert.Multiple(() =>
        {
            Assert.That(share.Wait(WAIT), Is.True);
            Assert.That(share.Result.IsAdmitted, Is.True);
            Assert.That(admission.Budget, Is.EqualTo(4));
        });
        share.Result.Dispose();
    }

    #endregion

    #region Tools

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
