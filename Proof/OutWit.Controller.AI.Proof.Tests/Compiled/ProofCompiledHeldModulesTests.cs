using OutWit.Controller.AI.Proof.Compiled;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Manifest;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Compiled;

/// <summary>
/// A manifest's module that the revision's library or toolchain already holds, which Lean would load in place of the
/// submitted one: refused <c>compiled_invalid</c> with a fixed sentence and the module's name, whether the library or
/// the toolchain's own library holds it; a project's own modules, and names that merely begin like a held one's, pass.
/// </summary>
[TestFixture]
public sealed class ProofCompiledHeldModulesTests
{
    #region Constants

    private const string DIGEST = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    #endregion

    #region Fields

    private ProofProfileFolder m_folder = null!;

    private ProofLeanSetup m_revision = null!;

    #endregion

    #region SetUp

    [SetUp]
    public void SetUp()
    {
        m_folder = new ProofProfileFolder();
        m_folder.Write("library/Mathlib/Logic/Basic.olean", "compiled");
        m_folder.Write("library/Mathlib.olean", "compiled");
        m_folder.Write("toolchain/lib/lean/Init/Prelude.olean", "compiled");
        m_folder.Write("toolchain/lib/lean/Lean.olean", "compiled");
        m_revision = new ProofLeanSetup { Root = m_folder.In("toolchain"), SearchPath = [m_folder.In("library")] };
    }

    [TearDown]
    public void TearDown()
    {
        m_folder.Dispose();
    }

    #endregion

    #region Held Tests

    [TestCase("Mathlib.Logic.Basic")]
    [TestCase("Mathlib")]
    [TestCase("Init.Prelude")]
    [TestCase("Lean")]
    public void AModuleTheRevisionHoldsIsRefusedTest(string module)
    {
        var refusal = Assert.Throws<ProofCompiledRefusal>(() => ProofCompiledHeldModules.Ensure(Files("Pro", "Pro.Main", module), m_revision))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Code, Is.EqualTo(ProofCompiledWords.COMPILED_INVALID));
            Assert.That(refusal.Message, Is.EqualTo($"{ProofCompiledHeldModules.SENTENCE}: {module}"));
            Assert.That(refusal.Message, Does.Not.Contain(m_folder.Path), "the refusal names no folder of the machine");
        });
    }

    [Test]
    public void AProjectsOwnModulesPassTest()
    {
        Assert.DoesNotThrow(() => ProofCompiledHeldModules.Ensure(Files("Pro", "Pro.Main", "Mathlib.Logic.Extra", "MathlibExtra", "Init.Pro", "LeanPro"), m_revision));
    }

    [Test]
    public void AFolderOfTheLibraryIsNoModuleTest()
    {
        // Mathlib/Logic is a folder of the library, not a module of it.
        Assert.That(ProofCompiledHeldModules.Held(["Mathlib.Logic"], ProofCompiledHeldModules.Roots(m_revision)), Is.Null);
    }

    [Test]
    public void TheRootsAreTheSearchPathAndTheToolchainsLibraryTest()
    {
        Assert.That(ProofCompiledHeldModules.Roots(m_revision), Is.EqualTo(new[] { m_folder.In("library"), Path.Combine(m_folder.In("toolchain"), "lib", "lean") }));
    }

    [Test]
    public void ARefusalNamesNoMoreOfAModuleThanItsBoundTest()
    {
        var name = "Mathlib." + new string('x', 100);
        m_folder.Write("library/Mathlib/" + new string('x', 100) + ".olean", "compiled");

        var refusal = Assert.Throws<ProofCompiledRefusal>(() => ProofCompiledHeldModules.Ensure(Files(name), m_revision))!;

        Assert.That(refusal.Message.Length, Is.LessThanOrEqualTo(ProofCompiledHeldModules.SENTENCE.Length + 2 + ProofCompiledRefusal.NAME_SHOWN + 3));
    }

    #endregion

    #region Tools

    private static ProofCompiledFiles Files(params string[] modules)
    {
        return ProofCompiledFiles.Of([.. modules.Select(module => new ProofReplayManifestModuleData { Module = module, Olean = DIGEST })], out _)!;
    }

    #endregion
}
