using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Tests.Mock;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofDegreeFake;

namespace OutWit.Controller.AI.Proof.Tests.Degree;

/// <summary>
/// How many processes the admission lets begin their import of the profile at once, on a machine whose figures the
/// test sets. On Windows no more than the commit free at that moment holds, without what the page files may still
/// grow by, those that run counted with what they have still to be charged; one always, and the next as soon as those
/// that run have been charged, have imported or have ended. A process that does not begin with an import waits for none, and
/// on Linux and macOS nobody does.
/// </summary>
[TestFixture]
public sealed class ProofDegreeAdmissionImportTests
{
    #region Constants

    private static readonly TimeSpan WAIT = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SHORT = TimeSpan.FromMilliseconds(400);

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

    #region Rule Tests

    // A process is charged 8.5 GiB.
    [TestCase(8.0, 0, true)]
    [TestCase(16.9, 1, false)]
    [TestCase(17.1, 1, true)]
    [TestCase(47.9, 4, true)]
    [TestCase(47.9, 5, false)]
    public void TheCommitFreeNowHoldsTheImportsThatRunAndOneMoreTest(double free, int running, bool holds)
    {
        // The page files may grow by far more than that: it is not there yet.
        var machine = Windows(cores: 16, total: 64, available: 50, limit: 67.9, charge: 67.9 - free, growth: 128);

        Assert.That(ProofDegree.HoldsImport(machine, Enumerable.Repeat(0L, running).ToList()), Is.EqualTo(holds));
    }

    // Two run, and the one that asks takes 8.5 GiB.
    [TestCase(4.0, 4.0, 17.4, false)]
    [TestCase(4.0, 4.0, 17.6, true)]
    [TestCase(8.0, 4.0, 13.4, false)]
    [TestCase(8.0, 4.0, 13.6, true)]
    [TestCase(20.0, 4.0, 13.1, true)]
    public void AnImportIsCountedWithWhatItHasStillToBeChargedTest(double first, double second, double free, bool holds)
    {
        var machine = Windows(cores: 16, total: 64, available: 50, limit: 60, charge: 60 - free, growth: 128);

        Assert.That(ProofDegree.HoldsImport(machine, [Bytes(first), Bytes(second)]), Is.EqualTo(holds));
    }

    [TestCase(7.4, false)]
    [TestCase(7.6, true)]
    [TestCase(8.5, true)]
    public void WhereNobodyIsBeingChargedTheNextBeginsWhateverIsFreeTest(double charged, bool holds)
    {
        // A gibibyte is free: the page file grows for the one that begins.
        var machine = Windows(cores: 16, total: 64, available: 50, limit: 60, charge: 59, growth: 128);

        Assert.That(ProofDegree.HoldsImport(machine, [Bytes(8.5), Bytes(charged)]), Is.EqualTo(holds));
    }

    #endregion

    #region Admission Tests

    [Test]
    public void ADozenProcessesDoNotBeginTogetherTest()
    {
        // The figures of a machine of 64 GB: twelve processes may run by them, five may begin.
        var admission = new ProofDegreeFake(Windows(cores: 16, total: 64, available: 50, limit: 67.9, charge: 20, growth: 128)).Admission();
        var asked = Enumerable.Range(0, 12).Select(_ => Ask(admission)).ToList();

        Assert.That(SpinWait.SpinUntil(() => admission.Importing == 5, WAIT), Is.True);
        Thread.Sleep(SHORT);
        Assert.That((admission.Importing, admission.Held), Is.EqualTo((5, 5)), "the others wait, though the machine holds them");

        // Each that has imported lets the next begin, and keeps its own share.
        var imported = new HashSet<ProofDegreeShare>();
        for (var done = 1; done <= 12; done++)
        {
            ProofDegreeShare? next = null;
            Assert.That(SpinWait.SpinUntil(() => (next = asked.FirstOrDefault(request => request.IsCompleted && !imported.Contains(request.Result))?.Result) != null, WAIT), Is.True);
            imported.Add(next!);
            next!.Imported();
            var expected = (Math.Min(5, 12 - done), Math.Min(12, 5 + done));
            Assert.That(SpinWait.SpinUntil(() => (admission.Importing, admission.Held) == expected, WAIT), Is.True, $"after {done}: {admission.Importing} import, {admission.Held} run");
        }

        asked.ForEach(request => request.Result.Dispose());
        Assert.That(admission.Held, Is.Zero);
    }

    [Test]
    public void AnImportThatWasChargedLetsTheNextBeginBeforeItEndsTest()
    {
        var machine = new ProofDegreeFake(Windows(cores: 16, total: 64, available: 50, limit: 30, charge: 15, growth: 128));
        var admission = machine.Admission();
        using var first = admission.EnterImport();
        var second = Ask(admission);
        Assert.That(second.Wait(SHORT), Is.False, "15 GiB are free, and two take 17");

        machine.Machine = Windows(cores: 16, total: 64, available: 50, limit: 30, charge: 21, growth: 128);
        first.Sampled(Bytes(6.0));
        Assert.That(second.Wait(SHORT), Is.False, "9 GiB are free, and the first has 2.5 still to take");

        first.Sampled(Bytes(7.8));
        Assert.Multiple(() =>
        {
            Assert.That(Within(second)?.IsAdmitted, Is.True, "the first has mapped the profile's files, though its import runs on");
            Assert.That((admission.Importing, admission.Held), Is.EqualTo((2, 2)));
        });
        Within(second)?.Dispose();
    }

    [Test]
    public void OneImportRunsWhateverTheCommitIsTest()
    {
        // The page file must grow for every one of them: they grow it one at a time.
        var admission = new ProofDegreeFake(Windows(cores: 16, total: 64, available: 50, limit: 68, charge: 66, growth: 128)).Admission();
        var first = admission.EnterImport();
        var second = Ask(admission);

        Assert.Multiple(() =>
        {
            Assert.That(first.IsAdmitted, Is.True);
            Assert.That(second.Wait(SHORT), Is.False);
        });

        // A process that died inside its import has ended it too.
        first.Dispose();
        Assert.That(Within(second)?.IsAdmitted, Is.True);
        Within(second)?.Dispose();
        Assert.That((admission.Importing, admission.Held), Is.EqualTo((0, 0)));
    }

    [Test]
    public void ACancelEndsTheWaitForAnImportTest()
    {
        var admission = new ProofDegreeFake(Windows(cores: 16, total: 64, available: 50, limit: 68, charge: 66, growth: 128)).Admission(TimeSpan.FromMinutes(1));
        using var first = admission.EnterImport();
        using var cancel = new CancellationTokenSource();
        var second = Task.Run(() => admission.EnterImport(cancel.Token));

        Assert.That(second.Wait(SHORT), Is.False);
        cancel.Cancel();

        Assert.Multiple(() =>
        {
            Assert.That(Within(second)?.Outcome, Is.EqualTo(ProofDegreeShareOutcome.Cancelled));
            Assert.That((admission.Importing, admission.Held), Is.EqualTo((1, 1)));
        });
    }

    [Test]
    public void AProcessThatDoesNotBeginWithAnImportWaitsForNoneTest()
    {
        var admission = new ProofDegreeFake(Windows(cores: 16, total: 64, available: 50, limit: 68, charge: 66, growth: 128)).Admission();
        using var first = admission.EnterImport();

        using var other = admission.Enter();
        using var small = admission.Enter(1L << 30);

        Assert.That((other.IsAdmitted, small.IsAdmitted, admission.Importing), Is.EqualTo((true, true, 1)));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void OnLinuxAndMacOsNobodyWaitsForAnImportTest(bool mac)
    {
        var machine = new ProofDegreeFake(mac ? Mac(cores: 8, total: 64, available: 60) : Linux(cores: 8, total: 64, available: 60));
        var admission = machine.Admission();

        var shares = Enumerable.Range(0, 8).Select(_ => admission.EnterImport()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(shares.Select(share => share.IsAdmitted), Is.All.True);
            Assert.That(machine.Reads, Is.EqualTo(1), "nor is the machine read for it");
        });
        shares.ForEach(share => share.Dispose());
    }

    [Test]
    public void AShareThatSaysTwiceThatItImportedCountsOnceTest()
    {
        var admission = Roomy();
        using var first = admission.EnterImport();
        using var second = admission.EnterImport();

        first.Imported();
        first.Imported();

        Assert.That((admission.Importing, admission.Held), Is.EqualTo((1, 2)));
    }

    #endregion

    #region Tools

    /// <summary>A request on a thread of its own, which ends with the test.</summary>
    private Task<ProofDegreeShare> Ask(ProofDegreeAdmission admission)
    {
        var token = m_end.Token;
        return Task.Factory.StartNew(() => admission.EnterImport(token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    /// <summary>What a request came to within the wait; null when it has not ended (its result is never waited for beyond).</summary>
    private static ProofDegreeShare? Within(Task<ProofDegreeShare> request)
    {
        return request.Wait(WAIT) ? request.Result : null;
    }

    #endregion
}
