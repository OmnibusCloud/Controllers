using OutWit.Controller.AI.Proof.Degree;

namespace OutWit.Controller.AI.Proof.Tests.Degree;

/// <summary>
/// The degree of <c>check</c> over fixed figures of the kinds of machines a fleet has: a 64 GB
/// desktop of 32 threads (on Windows, with its commit as measured, and on Linux), a 16 GB mini-PC
/// on Windows whose system takes a large share, a 5 GB Linux machine, a 16 GB Mac and an 8 GB
/// Mac; then each rule with the shape it refuses and the one it lets through: the cores, the
/// ceiling, the memory now, the commit now, the machine's whole memory, the growth a pooled
/// process may reach. The figures of the machine the tests run on are read and give an answer.
/// </summary>
[TestFixture]
public sealed class ProofDegreeTests
{
    #region Constants

    private const long GIB = 1L << 30;

    #endregion

    #region Machine Tests

    [Test]
    public void TheDesktopOnWindowsRunsThreeByItsCommitTest()
    {
        // 64 GB, 16 cores of 32 threads; a commit limit of 73 GiB, of which the machine charges about 40 by itself.
        var answer = ProofDegree.Of(Windows(cores: 32, total: 63.7, available: 30, limit: 73, charge: 40));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Degree, Is.EqualTo(3));
            Assert.That(answer.Limit, Is.EqualTo(ProofDegreeLimit.Commit));
            Assert.That(answer.Reason, Does.StartWith("3 processes: 33.0 GiB of the machine's commit are free"));
        });
    }

    [Test]
    public void TheDesktopOnLinuxStopsAtTheCeilingTest()
    {
        var answer = ProofDegree.Of(Linux(cores: 32, total: 62.7, available: 58));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Degree, Is.EqualTo(ProofDegree.CEILING));
            Assert.That(answer.Limit, Is.EqualTo(ProofDegreeLimit.Ceiling));
        });
    }

    [Test]
    public void TheWindowsMiniPcRunsOneByItsCommitTest()
    {
        // 16 GB; the page file as installed (2.6 GiB); the system and the client charge 7.6 GiB.
        var answer = ProofDegree.Of(Windows(cores: 16, total: 15.8, available: 7.0, limit: 18.4, charge: 7.6));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Degree, Is.EqualTo(1));
            Assert.That(answer.Limit, Is.EqualTo(ProofDegreeLimit.Commit));
            Assert.That(answer.Reason, Does.StartWith("1 process: "));
        });
    }

    [Test]
    public void AFiveGigabyteLinuxMachineCannotRunCheckTest()
    {
        var answer = ProofDegree.Of(Linux(cores: 4, total: 5.0, available: 2.0));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Degree, Is.Zero);
            Assert.That(answer.Limit, Is.EqualTo(ProofDegreeLimit.Machine));
            Assert.That(answer.Reason, Does.StartWith("this machine cannot run check: it has 5.0 GiB of memory"));
            Assert.That(answer.Reason, Does.Contain("one Lean process of the profile needs 8.7 GiB"));
        });
    }

    [Test]
    public void ASixteenGigabyteMacRunsByItsMemoryTest()
    {
        var answer = ProofDegree.Of(Mac(cores: 10, total: 16, available: 10));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Degree, Is.EqualTo(2));
            Assert.That(answer.Limit, Is.EqualTo(ProofDegreeLimit.Memory));
            Assert.That(answer.Reason, Does.Contain("10.0 GiB of memory are available"));
        });
    }

    [Test]
    public void AnEightGigabyteMacCannotRunCheckTest()
    {
        var answer = ProofDegree.Of(Mac(cores: 8, total: 8, available: 5));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Degree, Is.Zero);
            Assert.That(answer.Limit, Is.EqualTo(ProofDegreeLimit.Machine));
            Assert.That(answer.Reason, Does.Contain("below 16 GB macOS holds the profile only by paging"));
        });
    }

    #endregion

    #region Rule Tests

    [Test]
    public void TheCoresDecideWhenTheMemoryHoldsMoreTest()
    {
        // A hosted Linux runner: 4 cores, 16 GiB, 14.3 GiB available when the tests run.
        var answer = ProofDegree.Of(Linux(cores: 4, total: 15.6, available: 14.3));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Degree, Is.EqualTo(4));
            Assert.That(answer.Limit, Is.EqualTo(ProofDegreeLimit.Cores));
            Assert.That(answer.Reason, Does.StartWith("4 processes: one a core"));
        });
    }

    [Test]
    public void TheMemoryDecidesWhenItHoldsFewerThanTheCoresTest()
    {
        var answer = ProofDegree.Of(Linux(cores: 8, total: 15.6, available: 12.0));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Degree, Is.EqualTo(3), "(12.0 - 7.1) / 1.6");
            Assert.That(answer.Limit, Is.EqualTo(ProofDegreeLimit.Memory));
        });
    }

    [Test]
    public void AMachineWhoseMemoryIsTakenNowRunsNoneNowTest()
    {
        var answer = ProofDegree.Of(Linux(cores: 8, total: 15.6, available: 8.0));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Degree, Is.Zero);
            Assert.That(answer.Limit, Is.EqualTo(ProofDegreeLimit.Memory));
            Assert.That(answer.Reason, Does.StartWith("this machine cannot run check now: 8.0 GiB of memory are available"));
        });
    }

    [Test]
    public void AMachineWhoseCommitIsTakenNowRunsNoneNowTest()
    {
        var answer = ProofDegree.Of(Windows(cores: 8, total: 15.8, available: 9, limit: 20, charge: 11));

        Assert.Multiple(() =>
        {
            Assert.That(answer.Degree, Is.Zero);
            Assert.That(answer.Limit, Is.EqualTo(ProofDegreeLimit.Commit));
            Assert.That(answer.Reason, Does.StartWith("this machine cannot run check now: 9.0 GiB of the machine's commit are free"));
        });
    }

    [Test]
    public void OnWindowsTheCommitDecidesNotTheMemoryTest()
    {
        // Little memory available, much commit free: Windows pages, it does not refuse.
        var answer = ProofDegree.Of(Windows(cores: 8, total: 15.8, available: 2, limit: 48, charge: 8));

        Assert.That(answer.Degree, Is.EqualTo(4), "40 GiB of commit free / 9.5 GiB");
    }

    [Test]
    public void ThePooledProcessIsCountedWithItsGrowthTest()
    {
        // The 16 GB build runner as measured: a commit limit of 20.4 GiB, 3.4 charged.
        var machine = Windows(cores: 4, total: 16, available: 12.8, limit: 20_850 / 1024.0, charge: 3_472 / 1024.0);

        Assert.Multiple(() =>
        {
            Assert.That(ProofDegree.Of(machine).Degree, Is.EqualTo(1), "8.5 GiB and 1 GiB of growth a process");
            Assert.That(ProofDegree.Of(machine, growth: 0).Degree, Is.EqualTo(1), "17.0 GiB free / 8.5 GiB is just under 2");
            Assert.That(ProofDegree.Of(Windows(cores: 4, total: 16, available: 12.8, limit: 22, charge: 3.4), growth: 0).Degree, Is.EqualTo(2));
        });
    }

    [Test]
    public void TheCeilingHoldsWhateverTheMachineTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofDegree.Of(Linux(cores: 128, total: 1024, available: 1000)).Degree, Is.EqualTo(ProofDegree.CEILING));
            Assert.That(ProofDegree.Of(Windows(cores: 128, total: 1024, available: 1000, limit: 2048, charge: 10)).Degree, Is.EqualTo(ProofDegree.CEILING));
            Assert.That(ProofDegree.Of(Linux(cores: 16, total: 1024, available: 1000)).Limit, Is.EqualTo(ProofDegreeLimit.Cores), "16 cores: the cores and the ceiling agree");
        });
    }

    [Test]
    public void AMachineWhoseFiguresCouldNotBeReadRunsNoneTest()
    {
        var unread = new ProofDegreeMachine { Platform = ProofDegreePlatform.Windows, Cores = 8, TotalMemory = 0, AvailableMemory = 0 };

        Assert.That(ProofDegree.Of(unread).Degree, Is.Zero);
    }

    [Test]
    public void ANegativeGrowthIsRefusedTest()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ProofDegree.Of(Linux(cores: 4, total: 16, available: 14), growth: -1));
    }

    #endregion

    #region Current Tests

    [Test]
    public void TheFiguresOfThisMachineAreReadTest()
    {
        var machine = ProofDegreeMachine.Current();
        var answer = ProofDegree.Of(machine);
        TestContext.Out.WriteLine($"{machine.Platform}, {machine.Cores} cores, {machine.TotalMemory / (double)GIB:F1} GiB, {machine.AvailableMemory / (double)GIB:F1} available, "
            + $"commit {machine.CommitLimit / (double)GIB:F1} limit, {machine.CommitCharge / (double)GIB:F1} charged: {answer.Degree} ({answer.Reason})");

        Assert.Multiple(() =>
        {
            Assert.That(machine.Cores, Is.EqualTo(Environment.ProcessorCount));
            Assert.That(machine.TotalMemory, Is.GreaterThan(GIB));
            Assert.That(machine.AvailableMemory, Is.GreaterThan(0).And.LessThanOrEqualTo(machine.TotalMemory));
            Assert.That(answer.Reason, Is.Not.Empty);
            if (OperatingSystem.IsWindows())
                Assert.That(machine.CommitLimit, Is.GreaterThanOrEqualTo(machine.CommitCharge).And.GreaterThan(0));
            else
                Assert.That(machine.CommitLimit + machine.CommitCharge, Is.Zero);
        });
    }

    #endregion

    #region Tools

    private static ProofDegreeMachine Linux(int cores, double total, double available)
    {
        return new ProofDegreeMachine { Platform = ProofDegreePlatform.Linux, Cores = cores, TotalMemory = Bytes(total), AvailableMemory = Bytes(available) };
    }

    private static ProofDegreeMachine Mac(int cores, double total, double available)
    {
        return new ProofDegreeMachine { Platform = ProofDegreePlatform.MacOS, Cores = cores, TotalMemory = Bytes(total), AvailableMemory = Bytes(available) };
    }

    private static ProofDegreeMachine Windows(int cores, double total, double available, double limit, double charge)
    {
        return new ProofDegreeMachine
        {
            Platform = ProofDegreePlatform.Windows,
            Cores = cores,
            TotalMemory = Bytes(total),
            AvailableMemory = Bytes(available),
            CommitLimit = Bytes(limit),
            CommitCharge = Bytes(charge)
        };
    }

    private static long Bytes(double gibibytes)
    {
        return (long)(gibibytes * GIB);
    }

    #endregion
}
