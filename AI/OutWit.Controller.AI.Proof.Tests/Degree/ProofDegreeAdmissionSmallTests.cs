using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Tests.Mock;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofDegreeFake;

namespace OutWit.Controller.AI.Proof.Tests.Degree;

/// <summary>
/// The shares of processes that do not hold the profile, beside those of processes that do: a machine
/// too small for the profile gives them; either kind counts against the other; the cores bound both
/// together, also after a reading that raised what the memory holds; and a request does not wait for
/// ever on a machine whose memory is another program's.
/// </summary>
[TestFixture]
public sealed class ProofDegreeAdmissionSmallTests
{
    #region Constants

    private const long GIB = 1L << 30;

    private static readonly TimeSpan WAIT = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SHORT = TimeSpan.FromMilliseconds(300);

    #endregion

    #region Degree Tests

    [Test]
    public void AMachineTooSmallForTheProfileRunsSmallProcessesTest()
    {
        var machine = Linux(cores: 4, total: 5, available: 4);

        var answer = ProofDegree.Small(machine, GIB);

        Assert.Multiple(() =>
        {
            Assert.That(ProofDegree.Of(machine).Limit, Is.EqualTo(ProofDegreeLimit.Machine));
            Assert.That(answer.Degree, Is.EqualTo(4));
            Assert.That(answer.Reason, Does.Contain("4.0 GiB are left for processes of 1.0 GiB each"));
        });
    }

    [TestCase(10, "this machine cannot run it now: 13824 MiB are left for processes of 13834 MiB each")]
    [TestCase(200, "this machine cannot run it now: 13.5 GiB are left for processes of 13.7 GiB each")]
    public void FiguresThatReadTheSameInGibibytesAreShownInMebibytesTest(int more, string reason)
    {
        var answer = ProofDegree.Small(Linux(cores: 4, total: 16, available: 13.5), 27 * GIB / 2 + ((long)more << 20));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Degree, Is.Zero);
            Assert.That(answer.Reason, Is.EqualTo(reason));
        });
    }

    [Test]
    public void AMachineWithoutTheMemoryInAllIsToldSoTest()
    {
        var answer = ProofDegree.Small(Linux(cores: 4, total: 1.9, available: 1.8), GIB);

        Assert.Multiple(() =>
        {
            Assert.That((answer.Degree, answer.Limit), Is.EqualTo((0, ProofDegreeLimit.Machine)));
            Assert.That(answer.Reason, Is.EqualTo("this machine cannot run it: it has 1.9 GiB of memory, and the process may hold 1.0 GiB"));
        });
    }

    [Test]
    public void OnWindowsTheCommitCountsTest()
    {
        var answer = ProofDegree.Small(Windows(cores: 8, total: 16, available: 10, limit: 20, charge: 17.5), GIB);

        Assert.That((answer.Degree, answer.Limit), Is.EqualTo((2, ProofDegreeLimit.Commit)));
    }

    [Test]
    public void WhatIsOutIsCountedAgainstEitherKindTest()
    {
        var machine = Linux(cores: 16, total: 16, available: 13.5);

        Assert.Multiple(() =>
        {
            Assert.That(ProofDegree.Small(machine, GIB, reserved: 1).Degree, Is.EqualTo(4), "13.5 - 7.1 - 1.6 GiB");
            Assert.That(ProofDegree.Small(machine, GIB, beside: 3 * GIB).Degree, Is.EqualTo(10));
            Assert.That(ProofDegree.Of(machine).Degree, Is.EqualTo(4));
            Assert.That(ProofDegree.Of(machine, beside: 2 * GIB).Degree, Is.EqualTo(2), "13.5 - 2 - 7.1 GiB in processes of 1.6 GiB");
        });
    }

    #endregion

    #region Admission Tests

    [Test]
    public void SmallSharesAreGivenUpToTheMemoryAndGivenBackTest()
    {
        var admission = new ProofDegreeFake(Linux(cores: 16, total: 5, available: 3.5)).Admission();
        var shares = Enumerable.Range(0, 3).Select(_ => admission.Enter(GIB)).ToList();
        var fourth = Task.Run(() => admission.Enter(GIB));

        Assert.Multiple(() =>
        {
            Assert.That(shares.Select(share => share.IsAdmitted), Is.All.True);
            Assert.That(admission.Held, Is.EqualTo(3));
            Assert.That(fourth.Wait(SHORT), Is.False, "3.5 GiB hold three");
        });

        shares[1].Dispose();
        shares[1].Dispose();
        Assert.That(fourth.Wait(WAIT) && fourth.Result.IsAdmitted, Is.True);
        Assert.That(admission.Held, Is.EqualTo(3));
        fourth.Result.Dispose();
        shares.ForEach(share => share.Dispose());
        Assert.That(admission.Held, Is.Zero);
    }

    [Test]
    public void ASmallShareWaitsForAProcessOfTheProfileTest()
    {
        // (9 - 7.1) / 1.6: one process of the profile, and 0.3 GiB beside it.
        var admission = new ProofDegreeFake(Linux(cores: 16, total: 16, available: 9)).Admission();
        var large = admission.Enter();
        var small = Task.Run(() => admission.Enter(GIB));

        Assert.That(small.Wait(SHORT), Is.False);
        large.Dispose();
        Assert.That(small.Wait(WAIT) && small.Result.IsAdmitted, Is.True);

        var next = Task.Run(() => admission.Enter());
        Assert.That(next.Wait(SHORT), Is.False, "and the other way round");
        small.Result.Dispose();
        Assert.That(next.Wait(WAIT) && next.Result.IsAdmitted, Is.True);
        next.Result.Dispose();
    }

    [Test]
    public void TheCoresBoundWhatIsOutAlsoAfterARaiseTest()
    {
        var machine = new ProofDegreeFake(Linux(cores: 2, total: 64, available: 9));
        var admission = machine.Admission();
        using var first = admission.Enter();

        // Memory comes free for many more, and the machine still has two cores.
        machine.Machine = Linux(cores: 2, total: 64, available: 60);
        using var second = admission.Enter();
        using var end = new CancellationTokenSource();
        var third = Task.Run(() => admission.Enter(GIB, end.Token));

        Assert.That(second.IsAdmitted, Is.True);
        Assert.That(third.Wait(SHORT), Is.False);
        end.Cancel();
        Assert.That(third.Wait(WAIT) && third.Result.Outcome == ProofDegreeShareOutcome.Cancelled, Is.True);
    }

    #endregion

    #region Patience Tests

    [Test]
    public void AMachineWithoutRoomForLongIsRefusedTest()
    {
        var machine = new ProofDegreeFake(Linux(cores: 4, total: 16, available: 3));
        var admission = machine.Admission(patience: TimeSpan.FromMilliseconds(400));

        var asked = DateTime.UtcNow;
        var first = admission.Enter();
        var waited = DateTime.UtcNow - asked;
        asked = DateTime.UtcNow;
        var second = admission.Enter();

        Assert.Multiple(() =>
        {
            Assert.That(first.Outcome, Is.EqualTo(ProofDegreeShareOutcome.Refused), "its memory is another program's");
            Assert.That(first.Reason, Does.StartWith("this machine cannot run check now"));
            Assert.That(waited, Is.GreaterThan(TimeSpan.FromMilliseconds(350)));
            Assert.That(second.Outcome, Is.EqualTo(ProofDegreeShareOutcome.Refused));
            Assert.That(DateTime.UtcNow - asked, Is.LessThan(TimeSpan.FromMilliseconds(300)), "the next one does not wait as long again");
        });

        machine.Machine = Linux(cores: 4, total: 16, available: 12);
        using var later = admission.Enter();
        Assert.That(later.IsAdmitted, Is.True, "once the machine has room again");
    }

    [Test]
    public void ARequestWaitsForAsLongAsTheControllersOwnWorkTakesTest()
    {
        var admission = new ProofDegreeFake(Linux(cores: 4, total: 16, available: 9)).Admission(patience: TimeSpan.FromMilliseconds(200));
        var first = admission.Enter();
        var second = Task.Run(() => admission.Enter());

        Assert.That(second.Wait(TimeSpan.FromMilliseconds(800)), Is.False, "the share that is out comes back");
        first.Dispose();
        Assert.That(second.Wait(WAIT) && second.Result.IsAdmitted, Is.True);
        second.Result.Dispose();
    }

    #endregion
}
