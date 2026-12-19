using System.Text;
using OutWit.Common.Utils;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Delivery;

/// <summary>An export as it travels: packed and whole again; one of another size than stated, cut, or no packed file at all is refused, and no more of it is written than was stated.</summary>
[TestFixture]
public sealed class ProofExportPackingTests
{
    #region Fields

    private ProofProfileFolder m_folder = null!;
    private byte[] m_bytes = null!;
    private string m_packed = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_bytes = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, 100_000).Select(line => $"{{\"in\":{line},\"str\":{{\"pre\":0,\"str\":\"x{line % 97}\"}}}}\n")));
        m_packed = m_folder.In("export.zst");
        File.WriteAllBytes(m_folder.In("export.ndjson"), m_bytes);
        ProofExportPacking.Pack(m_folder.In("export.ndjson"), m_packed, CancellationToken.None);
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Tests

    [Test]
    public void AnExportComesBackTest()
    {
        var (bytes, sha256) = ProofExportPacking.Pack(m_folder.In("export.ndjson"), m_packed, CancellationToken.None);
        ProofExportPacking.Unpack(m_packed, m_folder.In("back"), m_bytes.Length, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllBytes(m_folder.In("back")), Is.EqualTo(m_bytes));
            Assert.That(bytes, Is.EqualTo(new FileInfo(m_packed).Length).And.LessThan(m_bytes.Length / 4));
            Assert.That(sha256, Is.EqualTo(ProofPackageCodec.HashFile(m_packed)));
        });
    }

    [TestCase(-1)]
    [TestCase(1)]
    [TestCase(-3_000_000)]
    public void AnExportOfAnotherSizeIsRefusedTest(int difference)
    {
        var refused = Assert.Throws<ProofPackageException>(() => ProofExportPacking.Unpack(m_packed, m_folder.In("back"), m_bytes.Length + difference, CancellationToken.None))!;

        Assert.Multiple(() =>
        {
            Assert.That(refused.Code, Is.EqualTo(ProofRunRefusals.EXPORT_SIZE_MISMATCH));
            Assert.That(new FileInfo(m_folder.In("back")).Length, Is.LessThanOrEqualTo(Math.Max(m_bytes.Length, m_bytes.Length + difference) + 1), "never more than one byte past what was stated");
        });
    }

    [Test]
    public void AFileThatIsNotPackedOrNotWholeIsRefusedTest()
    {
        var packed = File.ReadAllBytes(m_packed);
        foreach (var bytes in new[] { [], "no packed file"u8.ToArray(), packed[..^1], packed[..(packed.Length / 2)], packed[..5] })
        {
            File.WriteAllBytes(m_packed, bytes);
            var refused = Assert.Throws<ProofPackageException>(() => ProofExportPacking.Unpack(m_packed, m_folder.In("back"), m_bytes.Length, CancellationToken.None), $"{bytes.Length} bytes")!;
            Assert.That(refused.Code, Is.EqualTo(ProofResultWords.PACKAGE_UNREADABLE).Or.EqualTo(ProofRunRefusals.EXPORT_SIZE_MISMATCH));
        }
    }

    [Test]
    public void ARecordIsHeldToItsFormTest()
    {
        var honest = new ProofExportBlobData { BlobId = Guid.NewGuid(), BlobSha256 = new string('a', 64), BlobBytes = 10, Sha256 = new string('b', 64), Bytes = 100 };
        Assert.Multiple(() =>
        {
            Assert.That(ProofExportDelivery.IsWellFormed(honest), Is.True);
            Assert.That(ProofExportDelivery.IsWellFormed(honest.With(export => export.Bytes, ProofExportPacking.MAX_EXPORT_BYTES)), Is.True);
            Assert.That(ProofExportDelivery.IsWellFormed(null), Is.False);
            Assert.That(ProofExportDelivery.IsWellFormed(honest.With(export => export.BlobId, Guid.Empty)), Is.False);
            Assert.That(ProofExportDelivery.IsWellFormed(honest.With(export => export.BlobSha256, "")), Is.False);
            Assert.That(ProofExportDelivery.IsWellFormed(honest.With(export => export.Sha256, new string('B', 64))), Is.False);
            Assert.That(ProofExportDelivery.IsWellFormed(honest.With(export => export.Bytes, 0L)), Is.False);
            Assert.That(ProofExportDelivery.IsWellFormed(honest.With(export => export.Bytes, ProofExportPacking.MAX_EXPORT_BYTES + 1)), Is.False);
            Assert.That(ProofExportDelivery.IsWellFormed(honest.With(export => export.BlobBytes, 0L)), Is.False);
        });
    }

    #endregion
}
