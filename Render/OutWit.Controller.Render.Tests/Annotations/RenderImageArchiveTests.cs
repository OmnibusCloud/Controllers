using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Tests.Mock;

namespace OutWit.Controller.Render.Tests.Annotations;

/// <summary>
/// The archive of a chunk's PNGs: the same images give the same bytes; it is a zip any reader opens, of
/// stored entries named <c>images/frame_&lt;9 digits&gt;.png</c> in frame order, every time 1980-01-01 00:00,
/// no extra field, no comment, no data descriptor; and it is refused past its limit.
/// </summary>
[TestFixture]
public sealed class RenderImageArchiveTests
{
    #region Determinism Tests

    [Test]
    public void TheSameImagesGiveTheSameBytesTest()
    {
        var first = Write([1, 2, 17]);
        var second = Write([1, 2, 17]);

        Assert.Multiple(() =>
        {
            Assert.That(second, Is.EqualTo(first), "byte for byte");
            Assert.That(Write([1, 2, 18]), Is.Not.EqualTo(first), "and other images give other bytes");
        });
    }

    #endregion

    #region Format Tests

    [Test]
    public void AnyZipReaderReadsTheEntriesInFrameOrderTest()
    {
        var bytes = Write([3, 10, 1000000]);
        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);

        Assert.Multiple(() =>
        {
            Assert.That(archive.Entries.Select(entry => entry.FullName), Is.EqualTo(new[]
            {
                "images/frame_000000003.png", "images/frame_000000010.png", "images/frame_001000000.png"
            }));
            Assert.That(archive.Entries.Select(entry => entry.LastWriteTime.DateTime), Has.All.EqualTo(new DateTime(1980, 1, 1, 0, 0, 0)));
            Assert.That(archive.Entries.All(entry => entry.Comment.Length == 0), Is.True);

            using var entry = archive.Entries[1].Open();
            using var content = new MemoryStream();
            entry.CopyTo(content);
            Assert.That(content.ToArray(), Is.EqualTo(Image(10)));
        });
    }

    [Test]
    public void EveryEntryIsStoredWithFixedTimesAndNothingElseTest()
    {
        var bytes = Write([1, 2]);
        var position = 0;
        var images = new[] { Image(1), Image(2) };

        Assert.Multiple(() =>
        {
            for (var i = 0; i < 2; i++)
            {
                var local = bytes.AsSpan(position);
                Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(local), Is.EqualTo(0x04034B50u));
                Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(local[4..]), Is.EqualTo(10), "version needed: stored");
                Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(local[6..]), Is.Zero, "flags: no data descriptor");
                Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(local[8..]), Is.Zero, "method: stored");
                Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(local[10..]), Is.Zero, "time 00:00");
                Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(local[12..]), Is.EqualTo(0x21), "date 1980-01-01");
                Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(local[18..]), Is.EqualTo((uint)images[i].Length));
                Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(local[22..]), Is.EqualTo((uint)images[i].Length));
                Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(local[28..]), Is.Zero, "no extra field");
                var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(local[26..]);
                Assert.That(local.Slice(30 + nameLength, images[i].Length).ToArray(), Is.EqualTo(images[i]), "the bytes as given");
                position += 30 + nameLength + images[i].Length;
            }

            var end = bytes.AsSpan(bytes.Length - 22);
            Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(end), Is.EqualTo(0x06054B50u));
            Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(end[10..]), Is.EqualTo(2));
            Assert.That(BinaryPrimitives.ReadUInt16LittleEndian(end[20..]), Is.Zero, "no comment");
            Assert.That(BinaryPrimitives.ReadUInt32LittleEndian(end[16..]), Is.EqualTo((uint)position), "the central directory follows the entries");
        });
    }

    [Test]
    public void AnArchiveWithoutImagesIsAnEmptyZipTest()
    {
        var bytes = Write([]);
        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Has.Length.EqualTo(22));
            Assert.That(archive.Entries, Is.Empty);
        });
    }

    [Test]
    public void TheEntryNameHasNineDigitsTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(RenderImageArchive.EntryName(17), Is.EqualTo("images/frame_000000017.png"));
            Assert.That(RenderImageArchive.EntryName(123456789), Is.EqualTo("images/frame_123456789.png"));
        });
    }

    #endregion

    #region Limit Tests

    [Test]
    public void AnArchiveOverItsLimitIsAFaultTest()
    {
        using var output = new MemoryStream();
        var archive = new RenderImageArchive(output, maxBytes: 2 * 1024);
        archive.Add(RenderImageArchive.EntryName(1), new byte[900]);

        var exception = Assert.Throws<RenderAnnotatedFaultException>(() => archive.Add(RenderImageArchive.EntryName(2), new byte[1000]));

        Assert.Multiple(() =>
        {
            Assert.That(exception!.Fault, Is.EqualTo(RenderAnnotatedFault.ARCHIVE_TOO_LARGE));
            Assert.That(RenderImageArchive.MAX_BYTES, Is.EqualTo(256L * 1024 * 1024));
        });
    }

    [Test]
    public void AnEntryNameComesOnceTest()
    {
        using var output = new MemoryStream();
        var archive = new RenderImageArchive(output);
        archive.Add(RenderImageArchive.EntryName(1), Image(1));

        Assert.Throws<InvalidOperationException>(() => archive.Add(RenderImageArchive.EntryName(1), Image(1)));
    }

    #endregion

    #region Tools

    private static byte[] Image(int frame)
    {
        return RenderTestPng.Build(8, 4, salt: frame);
    }

    private static byte[] Write(int[] frames)
    {
        using var output = new MemoryStream();
        var archive = new RenderImageArchive(output);
        foreach (var frame in frames)
            archive.Add(RenderImageArchive.EntryName(frame), Image(frame));
        archive.Finish();
        return output.ToArray();
    }

    #endregion
}
