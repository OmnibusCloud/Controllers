using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Replay;

/// <summary>
/// A package of the full stage held to the rules before anything is fetched: the honest packages of both
/// verifications pass; each rule refuses its own breach with its node fault; a <c>kernel</c> package needs
/// no challenge's export.
/// </summary>
[TestFixture]
public sealed class ProofReplayPackageRulesTests
{
    #region Honest Tests

    [TestCase(ProofResultWords.COMPARE)]
    [TestCase(ProofResultWords.KERNEL)]
    public void AnHonestPackagePassesTest(string verification)
    {
        Assert.DoesNotThrow(() => ProofReplayPackageRules.EnsureAcceptable(ProofReplayPackages.Sample(verification), verification));
    }

    [Test]
    public void APlainExportWhoseBlobIsTheExportPassesTest()
    {
        var export = ProofReplayPackages.Export();
        var package = ProofReplayPackages.Package(ProofResultWords.KERNEL, export, export, Guid.NewGuid(), ProofReplayPackages.Challenge(), Guid.NewGuid());

        Assert.DoesNotThrow(() => ProofReplayPackageRules.EnsureAcceptable(package, ProofResultWords.KERNEL));
    }

    [Test]
    public void AKernelPackageNeedsNoChallengeTest()
    {
        var package = ProofReplayPackages.Sample(ProofResultWords.KERNEL);
        package.ChallengeExportBlobId = Guid.Empty;
        package.ChallengeExportSha256 = "";
        package.ChallengeExportBytes = 0;

        Assert.DoesNotThrow(() => ProofReplayPackageRules.EnsureAcceptable(package, ProofResultWords.KERNEL));
    }

    [Test]
    public void AnEmptyPolicyIsAPolicyTest()
    {
        var package = ProofReplayPackages.Sample();
        package.PermittedAxioms = [];

        Assert.DoesNotThrow(() => ProofReplayPackageRules.EnsureAcceptable(package, ProofResultWords.COMPARE));
    }

    #endregion

    #region Refusal Tests

    [TestCase("version", ProofResultWords.VERSION_MISMATCH)]
    [TestCase("verification", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("ticket", ProofResultWords.TICKET_INVALID)]
    [TestCase("blob", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("digest", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("compression", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("size", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("too-large", ProofResultWords.PACKAGE_TOO_LARGE)]
    [TestCase("plain-not-export", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("challenge-blob", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("challenge-size", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("lean", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("githash", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("no-theorem", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("theorem-twice", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("too-many-theorems", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("no-caps", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("caps-past-ceiling", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("wall-past-ceiling", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("policy", ProofResultWords.PACKAGE_INVALID)]
    public void EachRuleRefusesItsBreachTest(string breach, string code)
    {
        var package = ProofReplayPackages.Sample();
        Break(package, breach);

        var refused = Assert.Throws<ProofPackageException>(() => ProofReplayPackageRules.EnsureAcceptable(package, ProofResultWords.COMPARE));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Code, Is.EqualTo(code));
            Assert.That(refused.Message, Does.Not.Contain(package.Ticket), "a refusal names nothing of the package but numbers and fixed words");
        });
    }

    #endregion

    #region Tools

    private static void Break(ProofVerificationPackageData package, string breach)
    {
        switch (breach)
        {
            case "version": package.RequiredControllerVersion = "0.0.1"; break;
            case "verification": package.Verification = ProofResultWords.KERNEL; break;
            case "ticket": package.Ticket = "not-a-ticket"; break;
            case "blob": package.ExportBlobId = Guid.Empty; break;
            case "digest": package.ExportSha256 = "ABC"; break;
            case "compression": package.ExportCompression = "gzip"; break;
            case "size": package.ExportBytes = 0; break;
            case "too-large": package.ExportBytes = (16L << 30) + 1; break;
            case "plain-not-export": package.ExportCompression = ProofRunWords.NONE; break;
            case "challenge-blob": package.ChallengeExportBlobId = Guid.Empty; break;
            case "challenge-size": package.ChallengeExportBytes = 0; break;
            case "lean": package.Lean = ""; break;
            case "githash": package.LeanGithash = "a hash with spaces"; break;
            case "no-theorem": package.Theorems = []; break;
            case "theorem-twice": package.Theorems = [package.Theorems[0], package.Theorems[0]]; break;
            case "too-many-theorems": package.Theorems = [.. Enumerable.Range(0, 65).Select(index => "t" + index)]; break;
            case "no-caps": package.Caps = new ProofCapsData(); break;
            case "caps-past-ceiling": package.Caps = new ProofCapsData { MemoryBytes = (24L << 30) + 1, WallSeconds = 60 }; break;
            case "wall-past-ceiling": package.Caps = new ProofCapsData { MemoryBytes = 1L << 30, WallSeconds = 8 * 3600 + 1 }; break;
            case "policy": package.PermittedAxioms = [.. Enumerable.Range(0, 65).Select(index => "axiom" + index)]; break;
            default: throw new ArgumentOutOfRangeException(nameof(breach), breach, "no such breach");
        }
    }

    #endregion
}
