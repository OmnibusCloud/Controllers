using System.Text.Json;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Tests.Compiled.Real;
using OutWit.Controller.AI.Proof.Tests.Profile;
using OutWit.Controller.AI.Proof.Tests.Replay.Real;

namespace OutWit.Controller.AI.Proof.Tests.Certify.Real;

/// <summary>
/// <c>ProofReplay</c> end to end with Lean, as the build server runs it (<see cref="ProofCertifyRig"/>): PFR (the
/// check profile's revision) in the export form and in the compiled form with each <c>stages</c>, verified; another
/// revision (Carleson's, and a project of core Lean on its Lean), whose profile two machines make and the host settles
/// before the job; and the doctored set, each copy ending in the certificate the documents' contract gives it. Every certificate is held to its schema
/// and with the other documents to the validator.
/// </summary>
[TestFixture]
[Category(ProofProfileReal.LEAN)]
[NonParallelizable]
public sealed class ProofCertifyRealTests
{
    #region Constants

    private const string PFR = ProofReplayPins.PFR;

    #endregion

    #region Honest Tests

    [Test]
    [Category(ProofCertifyRig.CATEGORY)]
    public async Task TheExportFormIsCertifiedTest()
    {
        using var rig = ProofCertifyRig.Require();
        var export = Kit("pfr", "solution");
        var certificate = await rig.RunAsync("pfr-export-full", ProofCertifyRig.ExportManifest(PFR, export, Theorems(PFR)), rig.Challenge("pfr"), export, new ProofReplayOptionsData());

        Verified(certificate, "accepted complete", "two_kernels");
    }

    [TestCase(ProofStages.Full, "accepted complete", "two_kernels")]
    [TestCase(ProofStages.Fast, "accepted partial fast_only", "one_kernel")]
    [TestCase(ProofStages.Both, "accepted complete", "two_kernels")]
    [Category(ProofCertifyRig.CATEGORY)]
    public async Task TheCompiledFormIsCertifiedTest(ProofStages stages, string expected, string kernels)
    {
        using var rig = ProofCertifyRig.Require();
        var kit = Compiled("pfr");
        var certificate = await rig.RunAsync($"pfr-compiled-{stages.ToString().ToLowerInvariant()}", Manifest(kit), rig.Challenge("pfr"), Archive(kit),
            new ProofReplayOptionsData { Stages = stages });

        Verified(certificate, expected, kernels);
    }

    #endregion

    #region Revision Tests

    /// <summary>
    /// A limit of the challenge's rules, held so that it is seen when it moves. Carleson's challenge is written in Lean's
    /// module system, which a replay challenge does not take; the same statement written without it imports Mathlib's
    /// modules whole, and Lean then finds another instance of <c>NormedCommRing</c> for the complex numbers
    /// (<c>CommCStarAlgebra</c>'s, not <c>NormedField</c>'s) than the project's own module does. The comparator compares
    /// the terms: another statement. Everything before it holds: two machines make the revision's profile, the host
    /// settles it, the challenge is exported on it, and both kernels run on the export.
    /// </summary>
    [Test]
    [Category(ProofCertifyRig.REVISION)]
    public async Task AChallengeWrittenWithoutTheModuleSystemStatesAnotherTermTest()
    {
        using var rig = ProofCertifyRig.Require();
        var export = Kit("carleson", "solution");
        var certificate = await rig.RunAsync("carleson-export-full", ProofCertifyRig.ExportManifest(ProofReplayPins.CARLESON, export, ["classical_carleson_theorem"]), rig.Challenge("carleson"),
            export, new ProofReplayOptionsData());

        var compare = certificate.GetProperty("stages").GetProperty("full").GetProperty("verifications")[0];
        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("statement_mismatch complete"));
            Assert.That(compare.GetProperty("ending").GetProperty("message").GetString(), Does.Contain("theorem statement do not match: 'classical_carleson_theorem'"));
            Assert.That(certificate.GetProperty("versions").GetProperty("profile").GetProperty("machines_agreed").GetInt32(), Is.EqualTo(2), "two machines made the same profile");
        });
    }

    [Test]
    [Category(ProofCertifyRig.REVISION)]
    public async Task AnotherRevisionMakesItsProfileThenCertifiesAProjectOfCoreLeanTest()
    {
        using var rig = ProofCertifyRig.Require();
        var folder = Environment.GetEnvironmentVariable(ProofCertifyRig.REVISION_VARIABLE) ?? "";
        Assert.That(File.Exists(Path.Combine(folder, "facts.json")), Is.True, $"revision.py wrote its project ({ProofCertifyRig.REVISION_VARIABLE})");
        using var facts = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "facts.json")));
        var root = facts.RootElement;
        var revision = new ProofCertifyRevision(root.GetProperty("lean").GetString()!, root.GetProperty("lean_githash").GetString()!, root.GetProperty("mathlib").GetString()!);
        var export = Path.Combine(folder, "solution.ndjson.zst");
        var manifest = ProofCertifyRig.ExportManifest(revision, "probe", "https://github.com/OmnibusCloud/Controllers", root.GetProperty("commit").GetString()!,
            root.GetProperty("solution_module").GetString()!, export, ["Probe.main"]);

        var certificate = await rig.RunAsync("probe-revision-export-full", manifest, rig.Challenge("probe"), export, new ProofReplayOptionsData());

        Verified(certificate, "accepted complete", "two_kernels");
        Assert.That(certificate.GetProperty("versions").GetProperty("profile").GetProperty("machines_agreed").GetInt32(), Is.EqualTo(2), "two machines made the same profile");
    }

    #endregion

    #region Doctored Tests

    [TestCase("true", "statement_mismatch complete")]
    [TestCase("definition", "statement_mismatch complete")]
    [TestCase("removed", "undetermined complete")]
    [TestCase("cut", "undetermined complete")]
    [Category(ProofCertifyRig.DOCTORED)]
    public async Task ADoctoredExportEndsAsTheContractSaysTest(string copy, string expected)
    {
        using var rig = ProofCertifyRig.Require();
        var pins = ProofReplayPins.Read();
        var theorem = Theorems(PFR)[0];
        var export = Path.Combine(rig.Engine.Root, $"pfr-{copy}.ndjson");
        switch (copy)
        {
            case "true":
                ProofReplayDoctor.TrueStatement(Kit("pfr", "solution"), export, theorem);
                break;
            case "definition":
                ProofReplayDoctor.OtherHints(Kit("pfr", "solution"), export, pins.Of(PFR, "DEFINITION"));
                break;
            case "removed":
                ProofReplayDoctor.Without(Kit("pfr", "solution"), export, theorem);
                break;
            default:
                ProofReplayDoctor.CutBefore(Kit("pfr", "solution"), export, theorem);
                break;
        }

        var certificate = await rig.RunAsync($"doctored-{copy}", ProofCertifyRig.ExportManifest(PFR, export, Theorems(PFR)), rig.Challenge("pfr"), export, new ProofReplayOptionsData());
        File.Delete(export);

        Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo(expected));
        if (copy is "removed" or "cut")
            Assert.That(certificate.GetProperty("refusal").GetProperty("where").GetString(), Is.EqualTo("precheck"), "the nodes' pre-check refused the export before any kernel");
        else
            Assert.That(certificate.GetProperty("dimensions").GetProperty("statement_integrity").GetProperty("result").GetString(), Is.EqualTo("mismatch"));
    }

    [Test]
    [Category(ProofCertifyRig.DOCTORED)]
    public async Task AnotherWordingIsAnotherStatementTest()
    {
        using var rig = ProofCertifyRig.Require();
        var export = Kit("pfr", "solution");
        var certificate = await rig.RunAsync("doctored-wording", ProofCertifyRig.ExportManifest(PFR, export, Theorems(PFR)), rig.Challenge("pfr-wording"), export, new ProofReplayOptionsData());

        Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("statement_mismatch complete"));
    }

    [Test]
    [Category(ProofCertifyRig.DOCTORED)]
    public async Task AnAxiomOutsideThePolicyIsRefusedTest()
    {
        using var rig = ProofCertifyRig.Require();
        var export = Kit("pfr", "solution");
        var certificate = await rig.RunAsync("doctored-axiom", ProofCertifyRig.ExportManifest(PFR, export, Theorems(PFR)), rig.Challenge("pfr"), export,
            new ProofReplayOptionsData { PermittedAxioms = ["propext", "Quot.sound"] });

        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("axioms_refused complete"));
            Assert.That(certificate.GetProperty("dimensions").GetProperty("axiom_integrity").GetProperty("result").GetString(), Is.EqualTo("refused"));
        });
    }

    [Test]
    [Category(ProofCertifyRig.DOCTORED)]
    public async Task SorryIsRefusedByTheStatementCheckTest()
    {
        using var rig = ProofCertifyRig.Require();
        var kit = Compiled("pfr", "sorry");
        var certificate = await rig.RunAsync("doctored-sorry", Manifest(kit), rig.Challenge("pfr"), Archive(kit), new ProofReplayOptionsData());

        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("axioms_refused complete"));
            Assert.That(certificate.GetProperty("dimensions").GetProperty("statement_integrity").GetProperty("checked_by").GetString(), Is.EqualTo("statement_check"));
            Assert.That(certificate.GetProperty("stages").GetProperty("full").GetProperty("state").GetString(), Is.EqualTo("not_run"), "the refusal ended the run before the full stage");
        });
    }

    [Test]
    [Category(ProofCertifyRig.DOCTORED)]
    public async Task AProofTheKernelRejectsIsRejectedTest()
    {
        using var rig = ProofCertifyRig.Require();
        var kit = Compiled("probe", "rejected-root");
        var certificate = await rig.RunAsync("doctored-kernel", Manifest(kit), rig.Challenge("probe"), Archive(kit), new ProofReplayOptionsData { Stages = ProofStages.Both });

        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo("kernel_rejected complete"));
            Assert.That(certificate.GetProperty("stages").GetProperty("fast").GetProperty("outcome").GetString(), Is.EqualTo("kernel_rejected"), "the module replay rejects it too");
            Assert.That(certificate.GetProperty("inputs").GetProperty("export").GetProperty("statement_check").GetProperty("outcome").GetString(), Is.EqualTo("passed"),
                "the statement check runs no kernel and says nothing of proofs");
        });
    }

    #endregion

    #region Tools

    private static void Verified(JsonElement certificate, string expected, string kernels)
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofReplayHeld.Words(certificate), Is.EqualTo(expected));
            Assert.That(certificate.GetProperty("dimensions").GetProperty("kernel_verification").GetProperty("result").GetString(), Is.EqualTo(kernels));
            Assert.That(certificate.GetProperty("dimensions").GetProperty("execution_integrity").GetProperty("result").GetString(), Is.EqualTo("two_machines"));
        });
    }

    private static string Kit(string name, string part)
    {
        var folder = Environment.GetEnvironmentVariable(ProofReplayRealNode.KITS_VARIABLE) ?? "";
        var file = Path.Combine(folder, $"{name}-{part}.ndjson.zst");
        Assert.That(File.Exists(file), Is.True, $"kits.sh put {Path.GetFileName(file)} where the tests look for it ({ProofReplayRealNode.KITS_VARIABLE})");
        return file;
    }

    private static List<string> Theorems(string kit)
    {
        return ProofReplayPins.Read().Theorems(kit);
    }

    private static ProofCompiledKit Compiled(string name, string variant = ProofCompiledKit.HONEST)
    {
        var data = Environment.GetEnvironmentVariable(ProofCompiledRig.DATA_VARIABLE) ?? "";
        Assert.That(Directory.Exists(Path.Combine(data, name, variant)), Is.True, $"kits.py built {name}/{variant} ({ProofCompiledRig.DATA_VARIABLE})");
        return ProofCompiledKit.Of(data, name, variant);
    }

    private static byte[] Manifest(ProofCompiledKit kit)
    {
        return File.ReadAllBytes(Path.Combine(kit.Folder, "manifest.json"));
    }

    private static string Archive(ProofCompiledKit kit)
    {
        return Path.Combine(kit.Folder, "compiled.zip");
    }

    #endregion
}
