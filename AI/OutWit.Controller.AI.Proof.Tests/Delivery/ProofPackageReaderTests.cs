using System.Buffers.Binary;
using System.IO.Compression;
using MemoryPack;
using OutWit.Common.Utils;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Delivery;

/// <summary>
/// A package's blob: what is written comes back, each kind for itself; and a blob that is damaged, that is
/// another one, or that claims what it does not hold is refused with the code of it, without a frame being
/// held past its bound.
/// </summary>
[TestFixture]
public sealed class ProofPackageReaderTests
{
    #region Constants

    private const int FRAME = ProofPackageCodec.MAX_ENTRY_FRAME_BYTES;

    #endregion

    #region Fields

    private ProofProfileFolder m_folder = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Honest Tests

    [Test]
    public void WhatIsWrittenComesBackTest()
    {
        var items = Items(5);
        var read = ProofPackageReader.Read<ProofItemData>(Written(items), ProofPackageKind.Items, 5, FRAME);

        Assert.That(read.Zip(items).All(pair => pair.First.Is(pair.Second)), Is.True);
    }

    [Test]
    public void TheLargestItemFitsItsFrameTest()
    {
        // Three bytes of UTF-8 for each character is what MemoryPack may take at the most.
        var item = new ProofItemData
        {
            Id = new string('i', 64),
            Challenge = new string((char)0x2200, 16_384 / 3),
            Solution = new string((char)0x2200, 65_536 / 3),
            Open = [.. Enumerable.Range(0, 16).Select(_ => new string('o', 1024))],
            Tags = new string((char)0x2200, 256)
        };

        Assert.That(ProofPackageReader.Read<ProofItemData>(Written([item]), ProofPackageKind.Items, 1, FRAME).Single().Is(item), Is.True);
    }

    [Test]
    public void ARowOfEveryKindComesBackTest()
    {
        var export = new ProofExportBlobData { BlobId = Guid.NewGuid(), BlobSha256 = new string('a', 64), BlobBytes = 10, Sha256 = new string('b', 64), Bytes = 100 };
        var check = new ProofCheckRowData { Row = new ProofResultData { Index = 3, Id = "x", Verdict = ProofResultWords.ACCEPTED, Axioms = ["propext"], Seconds = 1.5 }, Export = export };
        var challenge = new ProofChallengeRowData { Index = 4, Key = "k", ExportKey = "e", Ticket = "t", Verdict = ProofResultWords.ACCEPTED, Execution = ProofResultWords.COMPLETED, Export = export, Seconds = 2, PeakBytes = 3, Errors = 1, Message = "m" };
        var confirm = new ProofConfirmRowData
        {
            Index = 5, Key = "k", Ticket = "t", Result = ProofRunWords.CONFIRMED, Outcome = ProofResultWords.ACCEPTED, Execution = ProofResultWords.COMPLETED, Refusal = "r", Message = "m",
            SolutionSha256 = "s", ChallengeSha256 = "c", Seconds = 2, PeakBytes = 3
        };
        var entry = new ProofConfirmEntryData { Index = 6, Key = "k", ChallengeKey = "c", ChallengeExportKey = "e", Theorem = "t", Solution = export, Challenge = export.Clone() };
        var statement = new ProofChallengeEntryData { Index = 7, Key = "k", Challenge = "theorem t : True := by sorry", Open = ["Nat"] };

        Assert.Multiple(() =>
        {
            Assert.That(Back(ProofPackageKind.Rows, check).Is(check), Is.True);
            Assert.That(Back(ProofPackageKind.ChallengeRows, challenge).Is(challenge), Is.True);
            Assert.That(Back(ProofPackageKind.ConfirmationRows, confirm).Is(confirm), Is.True);
            Assert.That(Back(ProofPackageKind.Confirmations, entry).Is(entry), Is.True);
            Assert.That(Back(ProofPackageKind.Challenges, statement).Is(statement), Is.True);
            Assert.That(check.Clone().Is(check) && challenge.Clone().Is(challenge) && confirm.Clone().Is(confirm) && entry.Clone().Is(entry) && statement.Clone().Is(statement), Is.True);
            Assert.That(check.With(row => row.Export, null).Is(check), Is.False);
            Assert.That(confirm.With(row => row.Outcome, "x").Is(confirm), Is.False);
            Assert.That(entry.With(row => row.Theorem, "x").Is(entry), Is.False);
            Assert.That(challenge.With(row => row.Errors, 2).Is(challenge), Is.False);
            Assert.That(statement.With(row => row.Key, "x").Is(statement), Is.False);
        });
    }

    #endregion

    #region Refusal Tests

    [Test]
    public void ABlobOfAnotherKindOrVersionIsRefusedTest()
    {
        var bytes = File.ReadAllBytes(Written(Items(1)));
        Refused(bytes, 1, ProofResultWords.PACKAGE_UNREADABLE, kind: ProofPackageKind.Challenges);
        foreach (var at in Enumerable.Range(0, ProofPackageCodec.HEADER_LENGTH))
            Refused([.. bytes.Select((value, index) => index == at ? (byte)(value + 1) : value)], 1, ProofResultWords.PACKAGE_UNREADABLE);
    }

    [Test]
    public void ABlobThatEndsAnywhereIsRefusedTest()
    {
        var bytes = File.ReadAllBytes(Written(Items(3)));
        for (var length = 0; length < bytes.Length; length++)
        {
            var code = Assert.Throws<ProofPackageException>(() => Read(bytes[..length], 3), $"{length} of {bytes.Length} bytes")!.Code;
            Assert.That(code, Is.EqualTo(ProofResultWords.PACKAGE_UNREADABLE).Or.EqualTo(ProofResultWords.PACKAGE_MISMATCH), $"{length} of {bytes.Length} bytes");
        }
    }

    [Test]
    public void MoreOrFewerEntriesThanNamedAreRefusedTest()
    {
        var bytes = File.ReadAllBytes(Written(Items(3)));
        Refused(bytes, 2, ProofResultWords.PACKAGE_MISMATCH);
        Refused(bytes, 4, ProofResultWords.PACKAGE_MISMATCH);
    }

    [TestCase(-1)]
    [TestCase(FRAME + 1)]
    [TestCase(int.MaxValue)]
    public void AFrameThatClaimsMoreThanItMayIsRefusedTest(int length)
    {
        Refused(Raw(stream =>
        {
            Span<byte> head = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(head, length);
            stream.Write(head);
        }), 1, ProofResultWords.PACKAGE_UNREADABLE);
    }

    [Test]
    public void AWholeFrameIsHeldToTheBoundTest()
    {
        // The frame is all there and an entry can be read from it: only its length is against it.
        var item = Items(1).Single();
        var path = Written([item]);
        var length = MemoryPackSerializer.Serialize(item).Length;

        Assert.That(ProofPackageReader.Read<ProofItemData>(path, ProofPackageKind.Items, 1, length).Single().Is(item), Is.True, "of the bound itself");
        Assert.That(Assert.Throws<ProofPackageException>(() => ProofPackageReader.Read<ProofItemData>(path, ProofPackageKind.Items, 1, length - 1))!.Code,
            Is.EqualTo(ProofResultWords.PACKAGE_UNREADABLE));
    }

    [Test]
    public void AFrameThatHoldsLessThanItClaimsIsRefusedTest()
    {
        Refused(Raw(stream =>
        {
            Span<byte> head = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(head, FRAME);
            stream.Write(head);
            stream.Write(new byte[100]);
        }), 1, ProofResultWords.PACKAGE_UNREADABLE);
    }

    [Test]
    public void AFrameThatIsNoEntryIsRefusedTest()
    {
        Refused(Raw(stream => ProofPackageCodec.WriteFrame(stream, "no entry at all"u8)), 1, ProofResultWords.PACKAGE_UNREADABLE);
        Refused(Raw(stream => ProofPackageCodec.WriteFrame(stream, MemoryPackSerializer.Serialize<ProofItemData>(null))), 1, ProofResultWords.PACKAGE_UNREADABLE);
        Refused(Raw(stream => ProofPackageCodec.WriteFrame(stream, [])), 1, ProofResultWords.PACKAGE_UNREADABLE);
    }

    [Test]
    public void BytesThatAreNoPackageNeverThrowAnythingElseTest()
    {
        var random = new Random(20_261_203);
        var honest = File.ReadAllBytes(Written(Items(3)));
        for (var round = 0; round < 2_000; round++)
        {
            var bytes = honest.ToArray();
            for (var change = 0; change <= round % 4; change++)
                bytes[random.Next(bytes.Length)] = (byte)random.Next(256);

            try
            {
                Read(bytes, 3);
            }
            catch (ProofPackageException)
            {
                // refused, with its code
            }
        }
    }

    [Test]
    public void IndicesAreHeldToTheirDigestTest()
    {
        var digest = ProofTickets.IndexDigest([4, 2, 9]);
        Assert.Multiple(() =>
        {
            Assert.That(() => ProofPackageReader.EnsureIndices([9, 2, 4], digest), Throws.Nothing, "in any order");
            Assert.That(() => ProofPackageReader.EnsureIndices([2, 4], digest), Throws.InstanceOf<ProofPackageException>());
            Assert.That(() => ProofPackageReader.EnsureIndices([2, 4, 4], ProofTickets.IndexDigest([2, 4, 4])), Throws.InstanceOf<ProofPackageException>(), "each once");
            Assert.That(() => ProofPackageReader.EnsureIndices([-1], ProofTickets.IndexDigest([-1])), Throws.InstanceOf<ProofPackageException>());
        });
    }

    #endregion

    #region Tools

    private static List<ProofItemData> Items(int count)
    {
        return [.. Enumerable.Range(0, count).Select(index => new ProofItemData { Index = index, Id = $"i{index}", Challenge = $"theorem t{index} : True := by sorry", Solution = "trivial", Open = ["Nat", "Real"], Tags = "a,b" })];
    }

    private string Written(IEnumerable<ProofItemData> items)
    {
        var path = m_folder.In("package.bin");
        ProofPackageWriter.Write(path, ProofPackageKind.Items, items);
        return path;
    }

    private T Back<T>(ProofPackageKind kind, T row) where T : class
    {
        var path = m_folder.In("row.bin");
        ProofPackageWriter.Write(path, kind, [row]);
        return ProofPackageReader.Read<T>(path, kind, 1, ProofPackageCodec.MAX_ROW_FRAME_BYTES).Single();
    }

    private static byte[] Raw(Action<BrotliStream> write)
    {
        using var stream = new MemoryStream();
        ProofPackageCodec.WriteHeader(stream, ProofPackageKind.Items);
        using (var packing = ProofPackageCodec.Compressing(stream))
            write(packing);

        return stream.ToArray();
    }

    private List<ProofItemData> Read(byte[] bytes, int count, ProofPackageKind kind = ProofPackageKind.Items)
    {
        var path = m_folder.In("read.bin");
        File.WriteAllBytes(path, bytes);
        return ProofPackageReader.Read<ProofItemData>(path, kind, count, FRAME);
    }

    private void Refused(byte[] bytes, int count, string code, ProofPackageKind kind = ProofPackageKind.Items)
    {
        Assert.That(Assert.Throws<ProofPackageException>(() => Read(bytes, count, kind))!.Code, Is.EqualTo(code));
    }

    #endregion
}
