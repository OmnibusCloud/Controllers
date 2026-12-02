using OutWit.Controller.AI.Proof.Degree;
using static OutWit.Controller.AI.Proof.Tests.Mock.ProofDegreeFake;

namespace OutWit.Controller.AI.Proof.Tests.Degree;

/// <summary>
/// How far the page files of a Windows machine may still grow: up to a stated maximum, or to the
/// bound of Windows' rule for a system-managed file where none is stated (three times the memory
/// or 4 GB, at most an eighth of the volume), and never into more than half of the volume's free
/// room; a file of fixed size grows by nothing; several files add up. The page files of the
/// machine the tests run on are read on Windows.
/// </summary>
[TestFixture]
public sealed class ProofDegreePageFilesTests
{
    #region Rule Tests

    [Test]
    public void AStatedMaximumBoundsTheGrowthTest()
    {
        var file = File(current: 4, maximum: 32, volumeFree: 200, volumeSize: 500);

        Assert.That(ProofDegreePageFiles.Growth([file], Bytes(16)), Is.EqualTo(Bytes(28)));
    }

    [Test]
    public void ASystemManagedFileGrowsToThreeTimesTheMemoryTest()
    {
        var file = File(current: 2.5, maximum: 0, volumeFree: 400, volumeSize: 1000);

        Assert.Multiple(() =>
        {
            Assert.That(ProofDegreePageFiles.SystemManaged(Bytes(16), 0), Is.EqualTo(Bytes(48)));
            Assert.That(ProofDegreePageFiles.Growth([file], Bytes(16)), Is.EqualTo(Bytes(45.5)));
        });
    }

    [Test]
    public void ASystemManagedFileIsBoundByAnEighthOfItsVolumeTest()
    {
        var file = File(current: 2.5, maximum: 0, volumeFree: 100, volumeSize: 256);

        Assert.Multiple(() =>
        {
            Assert.That(ProofDegreePageFiles.SystemManaged(Bytes(16), Bytes(256)), Is.EqualTo(Bytes(32)));
            Assert.That(ProofDegreePageFiles.Growth([file], Bytes(16)), Is.EqualTo(Bytes(29.5)));
        });
    }

    [Test]
    public void ASmallMachinesSystemManagedFileMayGrowToFourGigabytesTest()
    {
        Assert.That(ProofDegreePageFiles.SystemManaged(Bytes(1), 0), Is.EqualTo(ProofDegreePageFiles.SYSTEM_MANAGED_LEAST));
    }

    [Test]
    public void HalfOfTheVolumesFreeRoomBoundsTheGrowthTest()
    {
        var file = File(current: 4, maximum: 64, volumeFree: 10, volumeSize: 500);

        Assert.That(ProofDegreePageFiles.Growth([file], Bytes(16)), Is.EqualTo(Bytes(5)));
    }

    [Test]
    public void AFullVolumeOrAFixedFileGrowsByNothingTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofDegreePageFiles.Growth([File(current: 4, maximum: 64, volumeFree: 0, volumeSize: 500)], Bytes(16)), Is.Zero);
            Assert.That(ProofDegreePageFiles.Growth([File(current: 8, maximum: 8, volumeFree: 300, volumeSize: 500)], Bytes(16)), Is.Zero);
            Assert.That(ProofDegreePageFiles.Growth([], Bytes(16)), Is.Zero);
        });
    }

    [Test]
    public void TheGrowthOfSeveralFilesAddsUpTest()
    {
        var files = new[]
        {
            File(current: 4, maximum: 12, volumeFree: 100, volumeSize: 500),
            File(current: 1, maximum: 6, volumeFree: 100, volumeSize: 200)
        };

        Assert.That(ProofDegreePageFiles.Growth(files, Bytes(16)), Is.EqualTo(Bytes(13)));
    }

    #endregion

    #region Current Tests

    [Test]
    public void ThePageFilesOfThisMachineAreReadTest()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Ignore("Page files are read on Windows.");
            return;
        }

        var files = ProofDegreePageFiles.Read();
        foreach (var file in files)
        {
            TestContext.Out.WriteLine($"a page file of {Shown(file.Current)} GiB ({Shown(file.InUse)} in use, peak {Shown(file.Peak)}), "
                + $"bounds {Shown(file.Minimum)}-{Shown(file.Maximum)} GiB, its volume {Shown(file.VolumeFree)} of {Shown(file.VolumeSize)} GiB free");
        }

        Assert.That(files.Select(file => file.Current), Is.All.GreaterThanOrEqualTo(0));
    }

    #endregion

    #region Tools

    private static ProofDegreePageFile File(double current, double maximum, double volumeFree, double volumeSize)
    {
        return new ProofDegreePageFile { Current = Bytes(current), Maximum = Bytes(maximum), VolumeFree = Bytes(volumeFree), VolumeSize = Bytes(volumeSize) };
    }

    private static string Shown(long bytes)
    {
        return (bytes / (double)(1L << 30)).ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
    }

    #endregion
}
