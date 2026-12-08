using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Compiled;

/// <summary>
/// The share of the machine the exporter asks for: the default share of a process of the profile for the archives of
/// the kits, sixteen bytes a byte of the archive above it (the RH/GRH project's), never below the default; and what
/// the admission makes of it.
/// </summary>
[TestFixture]
public sealed class ProofCompiledExportRequestTests
{
    #region Constants

    /// <summary>The RH/GRH project's archive, in bytes.</summary>
    private const long LARGE_ARCHIVE = 935_134_377;

    #endregion

    #region Share Tests

    [TestCase(28_188_805L)]
    [TestCase(39_548_348L)]
    [TestCase(0L)]
    [TestCase(-5L)]
    public void TheKitsArchivesAskForTheDefaultShareTest(long archive)
    {
        Assert.That(ProofCompiledExportRequest.ShareOf(archive), Is.Zero);
    }

    [Test]
    public void TheLargeProjectsArchiveAsksForWhatItsExporterHeldTest()
    {
        var share = ProofCompiledExportRequest.ShareOf(LARGE_ARCHIVE);

        Assert.Multiple(() =>
        {
            Assert.That(share, Is.EqualTo(LARGE_ARCHIVE * 16));
            Assert.That(share, Is.GreaterThanOrEqualTo(13_396_357_120L), "at least what the exporter's tree held on it");
            Assert.That(share, Is.GreaterThanOrEqualTo((long)(13.9 * (1L << 30))), "at least the 13.9 GiB resident measured apart");
        });
    }

    [Test]
    public void TheShareIsNeverBelowTheDefaultTest()
    {
        var bound = ProofCompiledExportRequest.DEFAULT_SHARE / ProofCompiledExportRequest.BYTES_HELD_PER_ARCHIVE_BYTE;

        Assert.Multiple(() =>
        {
            Assert.That(ProofCompiledExportRequest.ShareOf(bound), Is.Zero, "at the bound: the default");
            Assert.That(ProofCompiledExportRequest.ShareOf(bound + 1), Is.GreaterThan(ProofCompiledExportRequest.DEFAULT_SHARE), "above it: more than the default");
            Assert.That(ProofCompiledExportRequest.ShareOf(long.MaxValue), Is.EqualTo(long.MaxValue), "an archive past any bound asks for all, and never wraps");
        });
    }

    [Test]
    public void AMachineOfSixteenGigabytesAdmitsTheLargeProjectsExporterAloneTest()
    {
        var machine = new ProofDegreeMachine { Platform = ProofDegreePlatform.Linux, Cores = 4, TotalMemory = 16_766_365_696, AvailableMemory = 15_500_000_000 };
        var admission = new ProofDegreeAdmission(() => machine);

        using var share = admission.Enter(ProofCompiledExportRequest.ShareOf(LARGE_ARCHIVE));

        Assert.That(share.IsAdmitted, Is.True, share.Reason);
    }

    [Test]
    public void AMachineOfEightGigabytesRefusesTheLargeProjectsExporterTest()
    {
        var machine = new ProofDegreeMachine { Platform = ProofDegreePlatform.Linux, Cores = 4, TotalMemory = 8L << 30, AvailableMemory = 7L << 30 };
        var admission = new ProofDegreeAdmission(() => machine);

        using var share = admission.Enter(ProofCompiledExportRequest.ShareOf(LARGE_ARCHIVE));

        Assert.That((share.IsAdmitted, share.Outcome), Is.EqualTo((false, ProofDegreeShareOutcome.Refused)), share.Reason);
    }

    #endregion
}
