using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Profile;

/// <summary>
/// The free disk of a folder's volume, whether two folders share it, and the words of a program that found none.
/// </summary>
[TestFixture]
public sealed class ProofProfileDiskTests
{
    #region Room Tests

    [Test]
    public void AFolderAndOneBelowItShareTheirRoomTest()
    {
        using var folder = new ProofProfileFolder();

        Assert.Multiple(() =>
        {
            Assert.That(ProofProfileDisk.Free(folder.Path), Is.Positive);
            Assert.That(ProofProfileDisk.Free(folder.In("not", "there")), Is.Positive, "by the folder above that is there");
            Assert.That(ProofProfileDisk.IsShared(folder.Path, folder.In("not", "there")), Is.True);
        });
    }

    #endregion

    #region Words Tests

    [TestCase("leantar ended with 1: failed to write: No space left on device (os error 28)", true)]
    [TestCase("There is not enough space on the disk.", true)]
    [TestCase("Disc quota exceeded", true)]
    [TestCase("no space is left for doubt about this theorem", false)]
    [TestCase("", false)]
    public void AFullDiskIsReadFromTheWordsTest(string said, bool full)
    {
        Assert.That(ProofProfileDisk.IsFull(said), Is.EqualTo(full));
    }

    [Test]
    public void ANumberMeansAFullDiskOnTheSystemThatGivesItTest()
    {
        // 112 is "host is down" on Linux.
        Assert.That(ProofProfileDisk.IsFull("... (os error 112)"), Is.EqualTo(OperatingSystem.IsWindows()));
    }

    #endregion
}
