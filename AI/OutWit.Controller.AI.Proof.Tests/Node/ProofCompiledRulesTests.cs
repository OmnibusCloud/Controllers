using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// The rules a package of a compiled form is held to on a node before anything is fetched: an export's package and a
/// replay's package as the host makes them are taken, and each that breaks a rule is refused with the code of that rule.
/// </summary>
[TestFixture]
public sealed class ProofCompiledRulesTests
{
    #region Constants

    private const string DIGEST = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string COMMIT = "611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9";

    #endregion

    #region Rules Tests

    [TestCase(ProofResultWords.EXPORT_COMPILED)]
    [TestCase(ProofResultWords.FAST)]
    public void AnHonestPackageIsTakenTest(string verification)
    {
        Assert.DoesNotThrow(() => ProofCompiledRules.Ensure(Package(verification), verification));
    }

    [TestCase("another version", ProofResultWords.VERSION_MISMATCH)]
    [TestCase("another verification", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("no ticket", ProofResultWords.TICKET_INVALID)]
    [TestCase("a Lean version not in the form of one", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a revision that is no commit", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("no archive", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("an archive past the bytes of a compiled form", ProofResultWords.PACKAGE_TOO_LARGE)]
    [TestCase("no modules", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("more modules than a compiled form has", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a profile without its manifest", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a solution module that begins as an option", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a theorem with an empty part", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a theorem twice", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("no theorem", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("an axiom with a space", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("caps past the ceilings", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("an export without the challenge's", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("an export that names modules", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a replay without modules", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a replay of a module twice", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a replay of a module the manifest lacks", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a replay that names a challenge's export", ProofResultWords.PACKAGE_INVALID)]
    public void APackageThatBreaksARuleIsRefusedWithItsCodeTest(string broken, string code)
    {
        var verification = broken.StartsWith("an export", StringComparison.Ordinal) ? ProofResultWords.EXPORT_COMPILED : ProofResultWords.FAST;
        var package = Package(verification);
        switch (broken)
        {
            case "another version": package.RequiredControllerVersion = "0.0.1"; break;
            case "another verification": package.Verification = ProofResultWords.EXPORT_COMPILED; break;
            case "no ticket": package.Ticket = "ticket"; break;
            case "a Lean version not in the form of one": package.Lean = "v4.36.0"; break;
            case "a revision that is no commit": package.Mathlib = "master"; break;
            case "no archive": package.ArchiveBlobId = Guid.Empty; break;
            case "an archive past the bytes of a compiled form": package.ArchiveBytes = ProofInputLimits.COMPILED_BYTES + 1; break;
            case "no modules": package.ModuleCount = 0; break;
            case "more modules than a compiled form has": package.ModuleCount = ProofInputLimits.COMPILED_MODULES + 1; break;
            case "a profile without its manifest": package.Profile!.ManifestSha256 = ""; break;
            case "a solution module that begins as an option": package.SolutionModule = "--run"; break;
            case "a theorem with an empty part": package.Theorems = ["Pro..main"]; break;
            case "a theorem twice": package.Theorems = ["Pro.main", "Pro.main"]; break;
            case "no theorem": package.Theorems = []; break;
            case "an axiom with a space": package.PermittedAxioms = ["Quot.sound", "prop ext"]; break;
            case "caps past the ceilings": package.Caps = new ProofCapsData { MemoryBytes = ProofCompiledRules.MAX_MEMORY + 1 }; break;
            case "an export without the challenge's": package.Challenge = null; break;
            case "an export that names modules": package.Batch = [0]; break;
            case "a replay without modules": package.Batch = []; break;
            case "a replay of a module twice": package.Batch = [0, 0]; break;
            case "a replay of a module the manifest lacks": package.Batch = [package.ModuleCount]; break;
            default: package.Challenge = Challenge(); break;
        }

        var refusal = Assert.Throws<ProofPackageException>(() => ProofCompiledRules.Ensure(package, verification))!;

        Assert.That(refusal.Code, Is.EqualTo(code));
    }

    [TestCase("Pro.Basic.main", true)]
    [TestCase("Marton.pfr_conjecture", true)]
    [TestCase("\u00abPro\u00bb.x", true)]
    [TestCase("", false)]
    [TestCase("-o", false)]
    [TestCase("Pro.", false)]
    [TestCase(".Pro", false)]
    [TestCase("Pro main", false)]
    [TestCase("Pro\nmain", false)]
    [TestCase(null, false)]
    public void ANameANodePassesToAProgramIsANameTest(string? name, bool taken)
    {
        Assert.That(ProofCompiledRules.IsName(name), Is.EqualTo(taken));
    }

    #endregion

    #region Tools

    private static ProofCompiledPackageData Package(string verification)
    {
        return new ProofCompiledPackageData
        {
            Verification = verification,
            Ticket = ProofTickets.New(),
            RequiredControllerVersion = ControllerBuildInfo.VERSION,
            Profile = new ProofProfileRefData { Id = "lean-4.36.0-mathlib-01234567", ManifestSha256 = DIGEST, BlobId = Guid.NewGuid(), Sha256 = DIGEST, Bytes = 4096 },
            Lean = "4.36.0",
            LeanGithash = COMMIT,
            Mathlib = COMMIT,
            ArchiveBlobId = Guid.NewGuid(),
            ArchiveSha256 = DIGEST,
            ArchiveBytes = 1 << 20,
            ModulesBlobId = Guid.NewGuid(),
            ModulesSha256 = DIGEST,
            ModulesBytes = 4096,
            ModuleCount = 3,
            SolutionModule = "Pro.Main",
            Theorems = ["Pro.main"],
            PermittedAxioms = ["propext", "Quot.sound", "Classical.choice"],
            Challenge = verification == ProofResultWords.EXPORT_COMPILED ? Challenge() : null,
            Batch = verification == ProofResultWords.EXPORT_COMPILED ? [] : [0, 2]
        };
    }

    private static ProofExportBlobData Challenge()
    {
        return new ProofExportBlobData { BlobId = Guid.NewGuid(), BlobSha256 = DIGEST, BlobBytes = 2048, Sha256 = DIGEST, Bytes = 4096 };
    }

    #endregion
}
