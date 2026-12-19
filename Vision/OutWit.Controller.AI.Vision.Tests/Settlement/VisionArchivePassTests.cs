using System.Security.Cryptography;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Settlement;

/// <summary>
/// One pass over an images archive: the checker reads the archive through the pass, which gives the file's SHA-256 from
/// the same bytes; every byte of the file is read once, whether the checker takes the archive, refuses it part way, or
/// is not given it; and reads in any order give the file's digest.
/// </summary>
[TestFixture]
public sealed class VisionArchivePassTests
{
    #region Constants

    private const int WIDTH = 6;

    private const int HEIGHT = 4;

    #endregion

    #region Tests

    [Test]
    public void TheCheckerReadsTheArchiveOnceAndThePassGivesItsDigestTest()
    {
        var (archive, images) = Archive([1, 2, 5]);
        using var file = new MemoryStream(archive);
        using var pass = new VisionArchivePass(file);

        var check = VisionImageArchiveChecker.Check(pass, WIDTH, HEIGHT, images);
        var read = pass.BytesRead;

        Assert.Multiple(() =>
        {
            Assert.That(check.Holds, Is.True, check.Word);
            Assert.That(read, Is.EqualTo(archive.LongLength), "the checker reads every byte once");
            Assert.That(pass.Sha256(), Is.EqualTo(Sha(archive)));
            Assert.That(pass.BytesRead, Is.EqualTo(archive.LongLength), "the digest reads nothing more");
        });
    }

    [Test]
    public void AnArchiveTheCheckerIsNotGivenIsReadOnceForItsDigestTest()
    {
        var (archive, _) = Archive([1, 2, 5]);
        using var file = new MemoryStream(archive);
        using var pass = new VisionArchivePass(file);

        Assert.Multiple(() =>
        {
            Assert.That(pass.Sha256(), Is.EqualTo(Sha(archive)));
            Assert.That(pass.BytesRead, Is.EqualTo(archive.LongLength));
        });
    }

    [TestCase(nameof(VisionTestArchiveKnobs.WrongCrc), VisionArchiveWords.ENTRY_CRC)]
    [TestCase(nameof(VisionTestArchiveKnobs.ArchiveComment), VisionArchiveWords.NOT_A_ZIP)]
    [TestCase(nameof(VisionTestArchiveKnobs.GapAfterEntries), VisionArchiveWords.LAYOUT)]
    public void AnArchiveTheCheckerRefusesPartWayIsReadOnceForItsDigestTest(string knob, string word)
    {
        var knobs = knob switch
        {
            nameof(VisionTestArchiveKnobs.WrongCrc) => new VisionTestArchiveKnobs { WrongCrc = true },
            nameof(VisionTestArchiveKnobs.ArchiveComment) => new VisionTestArchiveKnobs { ArchiveComment = true },
            _ => new VisionTestArchiveKnobs { GapAfterEntries = true }
        };
        var (archive, images) = Archive([1, 2, 5], knobs);
        using var file = new MemoryStream(archive);
        using var pass = new VisionArchivePass(file);

        var check = VisionImageArchiveChecker.Check(pass, WIDTH, HEIGHT, images);

        Assert.Multiple(() =>
        {
            Assert.That(check.Word, Is.EqualTo(word));
            Assert.That(pass.Sha256(), Is.EqualTo(Sha(archive)));
            Assert.That(pass.BytesRead, Is.EqualTo(archive.LongLength), "every byte once: what the checker read, and the rest for the digest");
        });
    }

    [Test]
    public void ReadsInAnyOrderGiveTheFilesDigestTest()
    {
        var bytes = new byte[10_000];
        new Random(7).NextBytes(bytes);
        using var file = new MemoryStream(bytes);
        using var pass = new VisionArchivePass(file);

        foreach (var (offset, count) in new[] { (9_990, 10), (5_000, 1_000), (0, 100), (50, 200), (5_500, 2_000), (9_000, 995) })
        {
            pass.Position = offset;
            pass.ReadExactly(new byte[count]);
        }

        Assert.That(pass.Sha256(), Is.EqualTo(Sha(bytes)));
    }

    #endregion

    #region Tools

    private static (byte[] Archive, List<(int Frame, string Sha256)> Images) Archive(int[] frames, VisionTestArchiveKnobs? knobs = null)
    {
        var entries = frames.Select(frame => (VisionImageArchiveChecker.EntryName(frame), VisionTestArchive.Png(WIDTH, HEIGHT, salt: frame))).ToList();
        return (VisionTestArchive.Zip(entries, knobs), [.. entries.Select((entry, index) => (frames[index], Sha(entry.Item2)))]);
    }

    private static string Sha(byte[] bytes)
    {
        return VisionLabelDigest.Hex(SHA256.HashData(bytes));
    }

    #endregion
}
