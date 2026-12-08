using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// A verification's inputs held to the package before any program reads them, packed and plain: a blob
/// of another size or digest is not worked on; an export the pre-check refuses ends the copy with the
/// pre-check's code and nothing is written; an export of another length or digest than the package's
/// ends it with <c>export_size_mismatch</c> or <c>export_digest_mismatch</c>; an honest export is written
/// into the job's folder with the digest the pre-check read; a challenge's export of another size or
/// digest is not worked on.
/// </summary>
[TestFixture]
public sealed class ProofReplayInputsTests
{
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

    [TestCase(true)]
    [TestCase(false)]
    public void AnHonestExportIsCheckedAndWrittenWithItsDigestTest(bool packed)
    {
        var (package, blob) = Make(packed);

        var (precheck, refusal) = ProofReplayInputs.Check(blob, package, null, CancellationToken.None);
        var written = ProofReplayInputs.Export(blob, package, Job(), null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(precheck.Verdict, Is.EqualTo(ProofExportCodes.ACCEPTED));
            Assert.That(refusal, Is.Empty);
            Assert.That(precheck.Sha256, Is.EqualTo(package.ExportSha256));
            Assert.That(precheck.BlobSha256, Is.EqualTo(packed ? package.ExportBlobSha256 : ""), "a packed blob's digest is the pre-check's too");
            Assert.That(precheck.Theorems, Is.EqualTo(3));
            Assert.That(ProofPackageCodec.HashFile(written), Is.EqualTo(package.ExportSha256));
            Assert.That(Path.GetFileName(written), Is.EqualTo(ProofReplayInputs.SOLUTION));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AnHonestChallengeIsWrittenWithItsDigestTest(bool packed)
    {
        var (package, _) = Make(true);
        var challenge = ProofReplayPackages.Challenge();
        var blob = m_folder.In("challenge.blob");
        File.WriteAllBytes(blob, packed ? ProofReplayPackages.Pack(challenge) : challenge);

        var (path, sha256) = ProofReplayInputs.Challenge(blob, package, Job(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(sha256, Is.EqualTo(package.ChallengeExportSha256));
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(challenge));
        });
    }

    #endregion

    #region Refusal Tests

    [TestCase(true)]
    [TestCase(false)]
    public void ABlobOfAnotherSizeOrDigestIsNotWorkedOnTest(bool packed)
    {
        var (package, blob) = Make(packed);
        var shorter = package.Clone();
        shorter.ExportBlobBytes--;
        var other = package.Clone();
        other.ExportBlobSha256 = new string('0', 64);

        Assert.Multiple(() =>
        {
            Assert.That(Assert.Throws<ProofPackageException>(() => ProofReplayInputs.Check(blob, shorter, null, CancellationToken.None))!.Code, Is.EqualTo(ProofResultWords.PACKAGE_HASH_MISMATCH));
            Assert.That(Assert.Throws<ProofPackageException>(() => ProofReplayInputs.Check(blob, other, null, CancellationToken.None))!.Code, Is.EqualTo(ProofResultWords.PACKAGE_HASH_MISMATCH));
        });
    }

    [Test]
    public void AnExportOfAnotherLengthAfterDecompressionEndsTheCopyTest()
    {
        var (package, blob) = Make(packed: true);
        package.ExportBytes++;

        Assert.That(ProofReplayInputs.Check(blob, package, null, CancellationToken.None).Refusal, Is.EqualTo(ProofRunRefusals.EXPORT_SIZE_MISMATCH));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AnExportOfAnotherDigestEndsTheCopyTest(bool packed)
    {
        var (package, blob) = Make(packed);
        package.ExportSha256 = new string('a', 64);
        if (!packed)
            package.ExportBlobSha256 = ProofReplayPackages.Sha256(File.ReadAllBytes(blob));

        var (precheck, refusal) = ProofReplayInputs.Check(blob, package, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(precheck.Verdict, Is.EqualTo(ProofExportCodes.ACCEPTED), "the pre-check's verdict stays its own");
            Assert.That(refusal, Is.EqualTo(ProofRunRefusals.EXPORT_DIGEST_MISMATCH));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public void APrecheckRefusalEndsTheCopyWithItsCodeTest(bool packed)
    {
        var (package, blob) = Make(packed);
        package.Theorems = [.. package.Theorems, "not_there"];

        var (precheck, refusal) = ProofReplayInputs.Check(blob, package, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(precheck.Verdict, Is.EqualTo(ProofExportCodes.THEOREM_MISSING));
            Assert.That(refusal, Is.Empty, "the pre-check's code is the refusal");
            Assert.That(Directory.GetFileSystemEntries(m_folder.Path).Select(Path.GetFileName), Has.None.EqualTo(ProofReplayInputs.SOLUTION));
        });
    }

    [Test]
    public void ABlobThatIsNoZstdIsTheCompressionsRefusalTest()
    {
        var (package, _) = Make(packed: true);
        var blob = m_folder.In("not-zstd.blob");
        var bytes = ProofReplayPackages.Export();
        File.WriteAllBytes(blob, bytes);
        package.ExportBlobBytes = bytes.Length;
        package.ExportBlobSha256 = ProofReplayPackages.Sha256(bytes);

        Assert.That(ProofReplayInputs.Check(blob, package, null, CancellationToken.None).Precheck.Verdict, Is.EqualTo(ProofExportCodes.COMPRESSION_INVALID));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AChallengeOfAnotherSizeOrDigestIsNotWorkedOnTest(bool packed)
    {
        var (package, _) = Make(true);
        var challenge = ProofReplayPackages.Challenge();
        var blob = m_folder.In("challenge.blob");
        File.WriteAllBytes(blob, packed ? ProofReplayPackages.Pack(challenge) : challenge);
        var longer = package.Clone();
        longer.ChallengeExportBytes++;
        var other = package.Clone();
        other.ChallengeExportSha256 = new string('b', 64);

        Assert.Multiple(() =>
        {
            Assert.That(Assert.Throws<ProofPackageException>(() => ProofReplayInputs.Challenge(blob, longer, Job(), CancellationToken.None))!.Code, Is.EqualTo(ProofResultWords.PACKAGE_HASH_MISMATCH));
            Assert.That(Assert.Throws<ProofPackageException>(() => ProofReplayInputs.Challenge(blob, other, Job(), CancellationToken.None))!.Code, Is.EqualTo(ProofResultWords.PACKAGE_HASH_MISMATCH));
        });
    }

    [Test]
    public void AnExportLongerThanStatedIsNotWrittenPastItTest()
    {
        var (package, blob) = Make(packed: true);
        var shorter = package.Clone();
        shorter.ExportBytes = 100;

        var refused = Assert.Throws<ProofPackageException>(() => ProofReplayInputs.Export(blob, shorter, Job(), null, CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Code, Is.EqualTo(ProofResultWords.PACKAGE_HASH_MISMATCH));
            Assert.That(new FileInfo(Path.Combine(Job(), ProofReplayInputs.SOLUTION)).Length, Is.EqualTo(101), "one byte past the stated length is the most written");
        });
    }

    #endregion

    #region Tools

    private (ProofVerificationPackageData Package, string Blob) Make(bool packed)
    {
        var export = ProofReplayPackages.Export();
        var bytes = packed ? ProofReplayPackages.Pack(export) : export;
        var blob = m_folder.In(packed ? "export.zst" : "export.ndjson");
        File.WriteAllBytes(blob, bytes);
        return (ProofReplayPackages.Package(ProofResultWords.COMPARE, export, bytes, Guid.NewGuid(), ProofReplayPackages.Challenge(), Guid.NewGuid()), blob);
    }

    private string Job()
    {
        var folder = m_folder.In("job");
        Directory.CreateDirectory(folder);
        return folder;
    }

    #endregion
}
