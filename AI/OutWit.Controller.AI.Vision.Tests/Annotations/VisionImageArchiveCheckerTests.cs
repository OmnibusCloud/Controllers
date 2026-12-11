using System.Text;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Tests.Mock;

namespace OutWit.Controller.AI.Vision.Tests.Annotations;

/// <summary>
/// The archive checker takes an archive as Render writes it and refuses one that is not, with the word of
/// the first rule it breaks: not stored, a time, a data descriptor, an extra field, a comment,
/// attributes, a CRC, bytes between the entries, names that are not the format's, entries that are not
/// the chunk's ok images in frame order, an image whose bytes are not its row's, a PNG with a chunk
/// Render drops, a PNG that is not 8-bit RGB or not the task's size, a PNG that is not well formed.
/// It reads the central directory and the PNGs' chunk headers. The archives these tests take are also
/// written for the build server's Python step, which holds them to Render's own checker
/// (<c>annotations.read_archive</c>, <c>png_chunks</c>).
/// </summary>
[TestFixture]
public sealed class VisionImageArchiveCheckerTests
{
    #region Constants

    private const int WIDTH = 6;

    private const int HEIGHT = 4;

    #endregion

    #region Holding Tests

    [Test]
    public void AnArchiveAsRenderWritesItHoldsTest()
    {
        var (archive, images) = Archive([1, 2, 5]);

        var check = Check(archive, images);
        Write("holds.zip", archive, images);

        Assert.Multiple(() =>
        {
            Assert.That(check.Word, Is.Null);
            Assert.That(check.Entries.Select(entry => entry.Name), Is.EqualTo(new[] { "images/frame_000000001.png", "images/frame_000000002.png", "images/frame_000000005.png" }));
            Assert.That(check.Entries.Select(entry => entry.Frame), Is.EqualTo(new[] { 1, 2, 5 }));
            Assert.That(check.Entries[0].Chunks, Is.EqualTo(new[] { "IHDR", "sRGB", "gAMA", "cHRM", "pHYs", "IDAT", "IEND" }));
            Assert.That(check.Entries[0].Offset, Is.Zero);
        });
    }

    [Test]
    public void AnEmptyArchiveHoldsForAChunkWithoutAnOkFrameTest()
    {
        var archive = VisionTestArchive.Zip([]);

        Assert.That(Check(archive, []).Word, Is.Null);
    }

    [Test]
    public void TheEntriesAreTheRowsImagesFromTheirRowsTest()
    {
        var rows = new[]
        {
            VisionTestRows.Ok(3, WIDTH, HEIGHT, new int[WIDTH * HEIGHT], image: Sha(Png(3))),
            VisionTestRows.Failed(4, WIDTH, HEIGHT, "index_not_integral")
        };
        var archive = VisionTestArchive.Zip([(VisionImageArchiveChecker.EntryName(3), Png(3))]);

        Assert.That(VisionImageArchiveChecker.Check(new MemoryStream(archive), rows).Word, Is.Null, "only the ok row's image is in the archive");
    }

    #endregion

    #region Refusal Tests

    [Test]
    public void EachRuleAnArchiveBreaksHasItsWordTest()
    {
        var (_, images) = Archive([1, 2]);
        var entries = images.Select(image => (VisionImageArchiveChecker.EntryName(image.Frame), Png(image.Frame))).ToList();

        var cases = new (string Name, byte[] Archive, string Word)[]
        {
            ("deflated", VisionTestArchive.Zip(entries, new VisionTestArchiveKnobs { Method = 8 }), VisionArchiveWords.CENTRAL_ENTRY),
            ("timed", VisionTestArchive.Zip(entries, new VisionTestArchiveKnobs { Time = 0x6000 }), VisionArchiveWords.CENTRAL_ENTRY),
            ("data-descriptor", VisionTestArchive.Zip(entries, new VisionTestArchiveKnobs { Flags = 8 }), VisionArchiveWords.CENTRAL_ENTRY),
            ("extra-field", VisionTestArchive.Zip(entries, new VisionTestArchiveKnobs { ExtraField = true }), VisionArchiveWords.CENTRAL_ENTRY),
            ("entry-comment", VisionTestArchive.Zip(entries, new VisionTestArchiveKnobs { EntryComment = true }), VisionArchiveWords.CENTRAL_ENTRY),
            ("attributes", VisionTestArchive.Zip(entries, new VisionTestArchiveKnobs { ExternalAttributes = 0x81A40000 }), VisionArchiveWords.CENTRAL_ENTRY),
            ("archive-comment", VisionTestArchive.Zip(entries, new VisionTestArchiveKnobs { ArchiveComment = true }), VisionArchiveWords.NOT_A_ZIP),
            ("crc", VisionTestArchive.Zip(entries, new VisionTestArchiveKnobs { WrongCrc = true }), VisionArchiveWords.ENTRY_CRC),
            ("gap", VisionTestArchive.Zip(entries, new VisionTestArchiveKnobs { GapAfterEntries = true }), VisionArchiveWords.LAYOUT),
            ("name", VisionTestArchive.Zip([("images/frame_1.png", entries[0].Item2), entries[1]]), VisionArchiveWords.ENTRY_NAME),
            ("folder", VisionTestArchive.Zip([("frame_000000001.png", entries[0].Item2), entries[1]]), VisionArchiveWords.ENTRY_NAME),
            ("order", VisionTestArchive.Zip([entries[1], entries[0]]), VisionArchiveWords.ENTRIES),
            ("missing", VisionTestArchive.Zip([entries[0]]), VisionArchiveWords.ENTRIES),
            ("foreign", VisionTestArchive.Zip([entries[0], (VisionImageArchiveChecker.EntryName(3), Png(3))]), VisionArchiveWords.ENTRIES),
            ("another-image", VisionTestArchive.Zip([entries[0], (entries[1].Item1, Png(9))]), VisionArchiveWords.IMAGE_DIGEST),
            ("not-a-zip", Encoding.ASCII.GetBytes("not an archive of images at all"), VisionArchiveWords.NOT_A_ZIP)
        };

        Assert.Multiple(() =>
        {
            foreach (var (name, archive, word) in cases)
            {
                Assert.That(Check(archive, images).Word, Is.EqualTo(word), name);
                Write($"refused-{name}.zip", archive, images);
            }
        });
    }

    [Test]
    public void EachRuleAPngBreaksHasItsWordTest()
    {
        var text = VisionTestArchive.Png(WIDTH, HEIGHT, before: ["sRGB", "tEXt"]);
        var time = VisionTestArchive.Png(WIDTH, HEIGHT, before: ["tIME"]);
        var rgba = VisionTestArchive.Png(WIDTH, HEIGHT, colorType: 6);
        var sixteen = VisionTestArchive.Png(WIDTH, HEIGHT, depth: 16);
        var size = VisionTestArchive.Png(WIDTH + 1, HEIGHT);
        var trailing = Png(1).Concat(new byte[] { 0 }).ToArray();
        var badCrc = Png(1);
        badCrc[^5] ^= 1;
        var noSignature = Png(1);
        noSignature[1] = (byte)'X';

        var cases = new (string Name, byte[] Png, string Word)[]
        {
            ("text-chunk", text, VisionArchiveWords.PNG_CHUNK),
            ("time-chunk", time, VisionArchiveWords.PNG_CHUNK),
            ("rgba", rgba, VisionArchiveWords.PNG_FORMAT),
            ("sixteen-bit", sixteen, VisionArchiveWords.PNG_FORMAT),
            ("size", size, VisionArchiveWords.PNG_SIZE),
            ("trailing-bytes", trailing, VisionArchiveWords.PNG_STRUCTURE),
            ("chunk-crc", badCrc, VisionArchiveWords.PNG_STRUCTURE),
            ("signature", noSignature, VisionArchiveWords.PNG_SIGNATURE)
        };

        Assert.Multiple(() =>
        {
            foreach (var (name, png, word) in cases)
            {
                var archive = VisionTestArchive.Zip([(VisionImageArchiveChecker.EntryName(1), png)]);
                var images = new List<(int, string)> { (1, Sha(png)) };
                Assert.That(Check(archive, images).Word, Is.EqualTo(word), name);
                Assert.That(Check(archive, images).Entry, Is.EqualTo(VisionImageArchiveChecker.EntryName(1)), $"{name}: the entry is named");
                Write($"refused-png-{name}.zip", archive, images);
            }
        });
    }

    [Test]
    public void TheCrcIsIsoHdlcTest()
    {
        Assert.That(VisionCrc32.Compute("123456789"u8), Is.EqualTo(0xCBF43926u), "the check value of CRC-32/ISO-HDLC");
    }

    #endregion

    #region Tools

    private static (byte[] Archive, List<(int Frame, string Sha256)> Images) Archive(int[] frames)
    {
        var entries = frames.Select(frame => (VisionImageArchiveChecker.EntryName(frame), Png(frame))).ToList();
        return (VisionTestArchive.Zip(entries), [.. frames.Select(frame => (frame, Sha(Png(frame))))]);
    }

    private static byte[] Png(int frame)
    {
        return VisionTestArchive.Png(WIDTH, HEIGHT, salt: frame);
    }

    private static string Sha(byte[] data)
    {
        return VisionLabelDigest.Hex(System.Security.Cryptography.SHA256.HashData(data));
    }

    private static VisionArchiveCheck Check(byte[] archive, IReadOnlyList<(int Frame, string Sha256)> images)
    {
        return VisionImageArchiveChecker.Check(new MemoryStream(archive), WIDTH, HEIGHT, images);
    }

    /// <summary>
    /// Writes an archive for the Python step: the archive, and a line saying what this checker found,
    /// which Render's checker must agree with (a refused archive is one it finds a problem in).
    /// </summary>
    private static void Write(string name, byte[] archive, IReadOnlyList<(int Frame, string Sha256)> images)
    {
        var folder = VisionTestPaths.PythonOut("archives");
        if (folder == null)
            return;

        File.WriteAllBytes(Path.Combine(folder, name), archive);
        var word = Check(archive, images).Word;
        File.WriteAllText(Path.Combine(folder, name + ".json"),
            $"{{\"width\":{WIDTH},\"height\":{HEIGHT},\"frames\":[{string.Join(',', images.Select(image => image.Frame))}],\"sha256\":[{string.Join(',', images.Select(image => $"\"{image.Sha256}\""))}],\"word\":{(word == null ? "null" : $"\"{word}\"")}}}");
    }

    #endregion
}
