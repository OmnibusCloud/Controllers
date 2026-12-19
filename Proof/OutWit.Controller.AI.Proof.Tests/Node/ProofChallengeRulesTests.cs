using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Challenge;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// What a node holds a replay's challenge package to before any program runs: an honest package is taken; each broken
/// rule is refused with its code. The challenge's texts are held to the rules of a challenge again (the host's preflight
/// held them first): its header's imports read as Lean reads them, each main theorem declared with <c>sorry</c>.
/// </summary>
[TestFixture]
public sealed class ProofChallengeRulesTests
{
    #region Constants

    private const string DIGEST = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string COMMIT = "611c117bfaf7b7ae1cfcf246ce6fba31e8f509e9";
    private const string TEXT = "import Mathlib\n\ntheorem sum_true : True := sorry\n";

    #endregion

    #region Package Tests

    [TestCase(false)]
    [TestCase(true)]
    public void AnHonestPackageIsTakenTest(bool profile)
    {
        var package = Package();
        if (!profile)
            package.Profile = null;

        Assert.DoesNotThrow(() => ProofChallengeRules.Ensure(package));
    }

    [TestCase("another version", ProofResultWords.VERSION_MISMATCH)]
    [TestCase("no ticket", ProofResultWords.TICKET_INVALID)]
    [TestCase("a Lean version not in the form of one", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a revision that is no commit", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a profile without its manifest", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("no modules", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a module twice", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a module past 64 KiB", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a text of another digest", ProofResultWords.PACKAGE_HASH_MISMATCH)]
    [TestCase("an option off the allow-list", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("heartbeats past their ceiling", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a thread stack past its ceiling", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("no theorem", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a theorem twice", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("an axiom with a space", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("caps past the ceilings", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a text a challenge may not hold", ProofResultWords.PACKAGE_INVALID)]
    [TestCase("a theorem no module declares", ProofResultWords.PACKAGE_INVALID)]
    public void APackageThatBreaksARuleIsRefusedWithItsCodeTest(string broken, string code)
    {
        var package = Package();
        switch (broken)
        {
            case "another version": package.RequiredControllerVersion = "0.0.1"; break;
            case "no ticket": package.Ticket = "ticket"; break;
            case "a Lean version not in the form of one": package.Lean = "v4.36.0"; break;
            case "a revision that is no commit": package.Mathlib = "master"; break;
            case "a profile without its manifest": package.Profile!.ManifestSha256 = ""; break;
            case "no modules": package.Modules = []; break;
            case "a module twice": package.Modules = [Module("Sample.Challenge", TEXT), Module("Sample.Challenge", TEXT)]; break;
            case "a module past 64 KiB": package.Modules = [Module("Sample.Challenge", TEXT + new string(' ', ProofChallengeRules.MAX_MODULE_BYTES))]; break;
            case "a text of another digest": package.Modules[0].Sha256 = DIGEST; break;
            case "an option off the allow-list": package.Options = [new ProofChallengeOptionData { Name = "debug.skipKernelTC", Value = "true" }]; break;
            case "heartbeats past their ceiling": package.Options = [new ProofChallengeOptionData { Name = "maxHeartbeats", Value = "99999999" }]; break;
            case "a thread stack past its ceiling": package.ThreadStackKb = long.MaxValue; break;
            case "no theorem": package.Theorems = []; break;
            case "a theorem twice": package.Theorems = ["sum_true", "sum_true"]; break;
            case "an axiom with a space": package.PermittedAxioms = ["prop ext"]; break;
            case "caps past the ceilings": package.Caps = new ProofCapsData { MemoryBytes = ProofCompiledRules.MAX_MEMORY + 1 }; break;
            case "a text a challenge may not hold": package.Modules = [Module("Sample.Challenge", TEXT + "\naxiom cheat : False\n")]; break;
            default: package.Theorems = ["another_theorem"]; break;
        }

        var refusal = Assert.Throws<ProofPackageException>(() => ProofChallengeRules.Ensure(package))!;

        Assert.That(refusal.Code, Is.EqualTo(code));
    }

    [TestCase("maxHeartbeats", "400000", true)]
    [TestCase("autoImplicit", "false", true)]
    [TestCase("autoImplicit", "no", false)]
    [TestCase("maxHeartbeats", "-1", false)]
    [TestCase("pp.all", "true", false)]
    public void AnOptionIsOfTheAllowListAndOfItsKindTest(string name, string value, bool taken)
    {
        Assert.That(ProofChallengeRules.IsOption(name, value), Is.EqualTo(taken));
    }

    #endregion

    #region Module Tests

    [TestCase("import Mathlib\nimport Sample.Basic -- the basics\n\ntheorem t : True := sorry\n", "Mathlib Sample.Basic")]
    [TestCase("/- a header -/\nimport Mathlib\n/- nested /- comment -/ -/\nimport Lean\ntheorem t : True := sorry\n", "Mathlib Lean")]
    [TestCase("theorem t : True := sorry\nimport Mathlib\n", "")]
    [TestCase("import\n", "")]
    [TestCase("/- (c) -/\nmodule\n\npublic import Mathlib\nimport Sample.Basic\n\n/-! doc -/\npublic section\n", "Mathlib Sample.Basic")]
    [TestCase("module\nmeta import Mathlib\nimport Lean\n", "")]
    [TestCase("import Mathlib\nmodule\nimport Lean\n", "Mathlib")]
    public void TheHeadersImportsAreReadAsLeanReadsThemTest(string text, string expected)
    {
        Assert.That(string.Join(' ', ProofChallengeModules.HeaderImports(text)), Is.EqualTo(expected));
    }

    [TestCase("module\nimport Mathlib\n", true)]
    [TestCase("-- a file\n/- of the module system -/\nmodule\n", true)]
    [TestCase("import Mathlib\nmodule\n", false)]
    [TestCase("modules\n", false)]
    [TestCase("theorem module : True := sorry\n", false)]
    public void AFileOfTheModuleSystemStartsWithItsWordTest(string text, bool expected)
    {
        Assert.That(ProofChallengeModules.IsModuleSystem(text), Is.EqualTo(expected));
    }

    [Test]
    public void ACarlesonShapedChallengeOfTheModuleSystemPassesAndSaysItDefinesNotationTest()
    {
        var modules = new List<ProofChallengeModuleData>
        {
            Module("Sample.Basic", "module\n\npublic import Mathlib\n\n@[expose] public noncomputable section\n\nnotation3 \"dist_{\" x \"}\" => x + 1\n"
                                   + "@[simp] abbrev two : Nat := 2\n"),
            Module("Sample.Challenge", "module\n\npublic import Mathlib\npublic import Sample.Basic\n\npublic section\n\ntheorem sum_true : dist_{1} = two := by\n  sorry\n")
        };

        Assert.Multiple(() =>
        {
            Assert.That(ProofChallengeModules.Check(modules, ["sum_true"]), Is.Empty);
            Assert.That(ProofChallengeModules.DefinesNotation(modules), Is.True);
            Assert.That(ProofChallengeModules.DefinesNotation([modules[1]]), Is.False, "a module that only reads a notation defines none");
        });
    }

    [Test]
    public void AModuleMayImportAnEarlierModuleOfTheChallengeTest()
    {
        var modules = new List<ProofChallengeModuleData>
        {
            Module("Sample.Basic", "import Mathlib\n\ndef two : Nat := 2\n"),
            Module("Sample.Challenge", "import Mathlib\nimport Sample.Basic\n\ntheorem sum_true : two = 2 := sorry\n")
        };

        Assert.That(ProofChallengeModules.Check(modules, ["sum_true"]), Is.Empty);
    }

    [Test]
    public void AModuleMayNotImportALaterModuleOfTheChallengeTest()
    {
        var modules = new List<ProofChallengeModuleData>
        {
            Module("Sample.Challenge", "import Mathlib\nimport Sample.Basic\n\ntheorem sum_true : True := sorry\n"),
            Module("Sample.Basic", "import Mathlib\n\ndef two : Nat := 2\n")
        };

        var refusals = ProofChallengeModules.Check(modules, ["sum_true"]);

        Assert.That(refusals.Select(refusal => refusal.Row), Is.EqualTo(new[] { 1 }));
    }

    #endregion

    #region Tools

    private static ProofChallengePackageData Package()
    {
        return new ProofChallengePackageData
        {
            Ticket = ProofTickets.New(),
            RequiredControllerVersion = ControllerBuildInfo.VERSION,
            Profile = new ProofProfileRefData { Id = "lean-4.36.0-mathlib-01234567", ManifestSha256 = DIGEST, BlobId = Guid.NewGuid(), Sha256 = DIGEST, Bytes = 4096 },
            Lean = "4.36.0",
            LeanGithash = COMMIT,
            Mathlib = COMMIT,
            Modules = [Module("Sample.Challenge", TEXT)],
            Options = [new ProofChallengeOptionData { Name = "autoImplicit", Value = "false" }],
            Theorems = ["sum_true"],
            PermittedAxioms = ["propext", "Quot.sound", "Classical.choice"]
        };
    }

    private static ProofChallengeModuleData Module(string name, string text)
    {
        return new ProofChallengeModuleData { Name = name, Text = text, Sha256 = ProofChallengeModules.Digest(text) };
    }

    #endregion
}
