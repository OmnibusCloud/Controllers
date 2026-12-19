using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Diagnostics;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// The caps of the full stage by the rule: the floors hold small exports, the shares a gigabyte give the
/// figures the specification states for the large ones, the wall cap is five minutes and a quarter of an
/// hour a gigabyte, the ceilings are 24 GiB and eight hours, and the rule is the one the capabilities
/// document states. A machine holds a cap only with it free now, and on Windows with its floor of commit
/// kept free beside it.
/// </summary>
[TestFixture]
public sealed class ProofReplayCapsTests
{
    #region Constants

    private const long KIT = 472_539_390;
    private const long KIT_CHALLENGE = 77_392_716;
    private const long LARGE = 5_172_274_528;
    private const long LARGE_CHALLENGE = 354_827_875;

    /// <summary>nanoda's peaks on macOS: a kit's, and the one at which a cap of 2.3 GiB a gigabyte ended a copy of the large export.</summary>
    private const double MAC_KIT_GIBIBYTES_PER_GB = 2.58;
    private const long MAC_LARGE_ENDED_AT = 12_786_810_880;

    #endregion

    #region Rule Tests

    [Test]
    public void AKitsCapsAreTheFloorsTest()
    {
        var compare = ProofReplayCaps.Of(ProofResultWords.COMPARE, KIT, KIT_CHALLENGE);
        var kernel = ProofReplayCaps.Of(ProofResultWords.KERNEL, KIT, 0);

        Assert.Multiple(() =>
        {
            Assert.That(compare.MemoryBytes, Is.EqualTo(ProofReplayCaps.COMPARE_FLOOR));
            Assert.That(kernel.MemoryBytes, Is.EqualTo(ProofReplayCaps.KERNEL_FLOOR));
            Assert.That(compare.WallSeconds, Is.EqualTo(kernel.WallSeconds));
            Assert.That(compare.WallSeconds / 60.0, Is.InRange(12.0, 12.2), "five minutes and a quarter of an hour a gigabyte: about 12 minutes");
        });
    }

    [Test]
    public void TheFloorsAreThreeGibibytesForCompareAndOneAndAHalfForKernelTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayCaps.COMPARE_FLOOR, Is.EqualTo(3L << 30), "the comparator of the honest kits reached 1.8 GB on macOS: 2 GiB left too little room");
            Assert.That(ProofReplayCaps.KERNEL_FLOOR, Is.EqualTo(3L << 29));
        });
    }

    [Test]
    public void ASmallExportsCapsAreTheFloorsWhateverItsSizeTest()
    {
        var compare = ProofReplayCaps.Of(ProofResultWords.COMPARE, 1, 1);
        var kernel = ProofReplayCaps.Of(ProofResultWords.KERNEL, 1, 0);

        Assert.That((compare.MemoryBytes, kernel.MemoryBytes), Is.EqualTo((3L << 30, 3L << 29)));
    }

    [Test]
    public void TheLargeExportsCapsAreTheSpecifiedFiguresTest()
    {
        var compare = ProofReplayCaps.Of(ProofResultWords.COMPARE, LARGE, LARGE_CHALLENGE);
        var kernel = ProofReplayCaps.Of(ProofResultWords.KERNEL, LARGE, LARGE_CHALLENGE);

        Assert.Multiple(() =>
        {
            Assert.That(compare.MemoryBytes / (double)ProofReplayCaps.GIBIBYTE, Is.InRange(13.5, 13.6));
            Assert.That(kernel.MemoryBytes / (double)ProofReplayCaps.GIBIBYTE, Is.InRange(14.6, 14.7));
            Assert.That(compare.WallSeconds / 60.0, Is.InRange(82, 83));
        });
    }

    [Test]
    public void TheSecondKernelsCapStandsATenthAboveWhatItTakesOnMacOsTest()
    {
        var large = ProofReplayCaps.Of(ProofResultWords.KERNEL, LARGE, 0);

        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayCaps.KERNEL_BYTES_PER_GB / (double)ProofReplayCaps.GIBIBYTE, Is.GreaterThanOrEqualTo(1.1 * MAC_KIT_GIBIBYTES_PER_GB));
            Assert.That(large.MemoryBytes, Is.GreaterThan(1.1 * MAC_LARGE_ENDED_AT), "a copy of the large export ended at its memory cap on macOS while another machine's was accepted");
        });
    }

    [Test]
    public void TheCapsMayPassTheCeilingsAndAreThenOutOfRangeTest()
    {
        var huge = ProofReplayCaps.Of(ProofResultWords.COMPARE, 9_000_000_000, 1_000_000_000);

        Assert.Multiple(() =>
        {
            Assert.That(huge.MemoryBytes, Is.GreaterThan(ProofReplayCaps.MEMORY_CEILING), "a cap past the ceiling is the host's refusal, never cut down");
            Assert.That(ProofReplayCaps.InRange(huge), Is.False);
            Assert.That(ProofReplayCaps.InRange(ProofReplayCaps.Of(ProofResultWords.KERNEL, LARGE, 0)), Is.True);
            Assert.That(ProofReplayCaps.InRange(new ProofCapsData { MemoryBytes = 1, WallSeconds = ProofReplayCaps.WALL_CEILING_SECONDS + 1 }), Is.False);
            Assert.That(ProofReplayCaps.InRange(new ProofCapsData { MemoryBytes = 0, WallSeconds = 60 }), Is.False);
            Assert.That(ProofReplayCaps.InRange(null), Is.False);
        });
    }

    [Test]
    public void AnotherVerificationHasNoCapsTest()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ProofReplayCaps.Of(ProofResultWords.CONFIRM, KIT, 0));
    }

    [Test]
    public void TheRuleIsTheOneTheCapabilitiesStateTest()
    {
        var stated = ProofCapabilities.Of(null).Caps;

        Assert.Multiple(() =>
        {
            Assert.That(stated.CompareFloorBytes, Is.EqualTo(ProofReplayCaps.COMPARE_FLOOR));
            Assert.That(stated.CompareBytesPerGb, Is.EqualTo(ProofReplayCaps.COMPARE_BYTES_PER_GB));
            Assert.That(stated.KernelFloorBytes, Is.EqualTo(ProofReplayCaps.KERNEL_FLOOR));
            Assert.That(stated.KernelBytesPerGb, Is.EqualTo(ProofReplayCaps.KERNEL_BYTES_PER_GB));
            Assert.That(stated.WallBaseSeconds, Is.EqualTo(ProofReplayCaps.WALL_BASE_SECONDS));
            Assert.That(stated.WallPerGbSeconds, Is.EqualTo(ProofReplayCaps.WALL_PER_GB_SECONDS));
            Assert.That(stated.WindowsFreeCommitFloorBytes, Is.EqualTo(ProofReplayCaps.WINDOWS_FREE_COMMIT_FLOOR));
        });
    }

    #endregion

    #region Machine Tests

    [Test]
    public void AMachineWithTheCapFreeHoldsItTest()
    {
        var machine = ProofDegreeFake.Linux(cores: 4, total: 16, available: 15);

        Assert.That(ProofReplayMachine.Holds(new ProofDegreeFake(machine).Admission(), machine, ProofDegreeFake.Bytes(13.5)).Holds, Is.True);
    }

    [Test]
    public void AMachineWithoutTheCapFreeNowRefusesItTest()
    {
        var machine = ProofDegreeFake.Linux(cores: 4, total: 16, available: 12);
        var (holds, reason) = ProofReplayMachine.Holds(new ProofDegreeFake(machine).Admission(), machine, ProofDegreeFake.Bytes(13.5));

        Assert.Multiple(() =>
        {
            Assert.That(holds, Is.False);
            Assert.That(reason, Does.Contain("12.0 GiB").And.Contain("13.5 GiB"));
        });
    }

    [Test]
    public void AMachineTooSmallEverRefusesItTest()
    {
        var machine = ProofDegreeFake.Mac(cores: 3, total: 7, available: 6.5);

        Assert.That(ProofReplayMachine.Holds(new ProofDegreeFake(machine).Admission(), machine, ProofDegreeFake.Bytes(11.9)).Holds, Is.False);
    }

    [Test]
    public void AWindowsMachineKeepsItsFloorOfCommitFreeTest()
    {
        // 64 GiB of memory; 40 GiB of the 73 GiB limit charged: 33 GiB can be charged, 25 GiB beside the floor.
        var roomy = ProofDegreeFake.Windows(cores: 16, total: 64, available: 30, limit: 73, charge: 40);
        var cap = ProofDegreeFake.Bytes(13.5);
        var holds = ProofReplayMachine.Holds(new ProofDegreeFake(roomy).Admission(), roomy, cap);

        // A 16 GiB machine with a commit limit of 24 GiB and 6 GiB charged: 18 GiB can be charged, 10 GiB beside the floor.
        var small = ProofDegreeFake.Windows(cores: 4, total: 16, available: 13, limit: 24, charge: 6);
        var refused = ProofReplayMachine.Holds(new ProofDegreeFake(small).Admission(), small, ProofDegreeFake.Bytes(11.9));
        var fits = ProofReplayMachine.Holds(new ProofDegreeFake(small).Admission(), small, ProofDegreeFake.Bytes(9.5));

        Assert.Multiple(() =>
        {
            Assert.That(holds.Holds, Is.True);
            Assert.That(refused.Holds, Is.False, "the cap fits the commit, but not beside the floor");
            Assert.That(refused.Reason, Does.Contain("8.0 GiB the machine keeps free"));
            Assert.That(fits.Holds, Is.True);
        });
    }

    #endregion
}
