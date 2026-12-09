using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The allow-list of a module of a <c>replay</c> challenge (the corpus holds each entry's refusal and honest shape): what
/// an accepted module says of itself, the rule of a notation's atoms, the lists held to what their documentation says,
/// and the texts of a <c>check</c> item, which take none of it.
/// </summary>
[TestFixture]
public sealed class ProofLangModuleRulesTests
{
    #region Constants

    /// <summary>A construct of each kind the allow-list of a module takes, each a whole module.</summary>
    private static readonly string[] CONSTRUCTS =
    [
        "module\nimport Mathlib", "module\npublic import Mathlib", "@[expose] public noncomputable section", "public def f : Nat := 1", "private def f : Nat := 1",
        "structure P where\n  x : Nat", "class C (\u03b1 : Type) where\n  x : \u03b1", "@[mk_iff] class inductive Q : Prop where\n  | mk : Q", "inductive T where\n  | a",
        "instance : Inhabited Nat := \u27e80\u27e9", "abbrev f : Nat := 1", "export Nat (succ)", "attribute [simp] Nat.add_zero", "@[simp] def f : Nat := 1",
        "set_option autoImplicit false in\ndef f := 1", "set_option linter.style.longLine false", "variable (n : Nat) in\ndef f := n", "open Nat in\ndef f := 1",
        "notation \"\u2135\" => Nat", "notation3 \"dist_{\" x \"}\" => x"
    ];

    #endregion

    #region Reading Tests

    [Test]
    public void AnAcceptedModuleSaysWhetherItIsOfTheModuleSystemAndDefinesNotationTest()
    {
        var system = ProofLangRuns.Module("module\n\npublic import Mathlib\n\n@[expose] public section\n\nnotation3 \"dist_{\" x \"}\" => x\n\ntheorem a : True := sorry\n").Value!;
        var plain = ProofLangRuns.Module("import Mathlib\n\ntheorem a : True := sorry\n").Value!;

        Assert.Multiple(() =>
        {
            Assert.That((system.IsModule, system.DefinesNotation), Is.EqualTo((true, true)));
            Assert.That((plain.IsModule, plain.DefinesNotation), Is.EqualTo((false, false)));
            Assert.That(system.Imports, Is.EqualTo(new[] { "Mathlib" }), "a public import is an import");
            Assert.That(system.Theorems, Is.EqualTo(new[] { "a" }));
        });
    }

    [Test]
    public void APrivateTheoremDeclaresNoNameAManifestCanNameTest()
    {
        var module = ProofLangRuns.Module("namespace A\nprivate theorem b : True := sorry\nprotected theorem c : True := sorry\ntheorem d : True := sorry\nend A").Value!;

        Assert.That(module.Theorems, Is.EqualTo(new[] { "A.c", "A.d" }));
    }

    [Test]
    public void AModuleThatOnlyReadsANotationDefinesNoneTest()
    {
        Assert.That(ProofLangRuns.Module("theorem a : (notation3 = 1) := sorry").IsAccepted, Is.False, "the word starts a command wherever it stands");
        Assert.That(ProofLangRuns.Module("theorem a : Foo.notation3 = 1 := sorry").Value!.DefinesNotation, Is.False, "a part of a name is a name");
    }

    #endregion

    #region Atom Tests

    [TestCase("\"dist_{\"", true)]
    [TestCase("\", \"", true)]
    [TestCase("\"}\"", true)]
    [TestCase("\"\u2135\"", true)]
    [TestCase("\" \u25b3 \"", true)]
    [TestCase("\"a--\"", false)]
    [TestCase("\"a/\"", false)]
    [TestCase("\"a'\"", false)]
    [TestCase("\"a`\"", false)]
    [TestCase("\"a\u00ab\"", false)]
    [TestCase("\"a\u00bb\"", false)]
    [TestCase("\"#a\"", false)]
    [TestCase("\"a%\"", false)]
    [TestCase("\"a:\"", false)]
    [TestCase("\"a@\"", false)]
    [TestCase("\"a\\\\\"", false)]
    [TestCase("\"a b\"", false)]
    [TestCase("\"\"", false)]
    [TestCase("\"  \"", false)]
    [TestCase("\"sorry\"", false)]
    [TestCase("\"by\"", false)]
    [TestCase("\"in\"", false)]
    [TestCase("\"def\"", false)]
    [TestCase("\"module\"", false)]
    [TestCase("\"noncomputable\"", false)]
    [TestCase("\"run_cmd\"", false)]
    public void AnAtomJoinsOnlyCharactersEveryReadingReadsAlikeTest(string literal, bool expected)
    {
        Assert.That(ProofLangNotationRules.IsAtom(literal), Is.EqualTo(expected));
    }

    #endregion

    #region List Tests

    [Test]
    public void TheListsAreWhatTheirDocumentationSaysTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangModuleWords.ATTRIBUTES, Is.EquivalentTo(new[] { "simp", "instance", "reducible", "implicit_reducible", "expose", "fun_prop", "mk_iff", "nolint", "ext" }));
            Assert.That(ProofLangModuleWords.ATTRIBUTES.Intersect(ProofLangWords.REFUSED_ATTRIBUTES), Is.Empty, "no attribute refused in every text is let in");
            Assert.That(ProofLangModuleWords.COMMANDS.Intersect(ProofLangWords.REFUSED), Is.EquivalentTo(new[] { "import", "notation", "notation3" }),
                "of the refused words only those a module holds as commands of its own");
            Assert.That(ProofLangModuleWords.COMMANDS.Except(ProofLangWords.COMMANDS), Is.Empty, "every command of a module starts a command");
            Assert.That(ProofLangModuleWords.DECLARATION_MODIFIERS.Concat(ProofLangModuleWords.SCOPE_MODIFIERS).Concat(ProofLangModuleWords.SECTION_MODIFIERS),
                Has.None.EqualTo("meta").And.None.EqualTo("unsafe").And.None.EqualTo("partial").And.None.EqualTo("nonrec"));
            Assert.That(ProofLangModuleWords.OPTIONS, Is.EquivalentTo(ProofInputLimits.CHALLENGE_OPTIONS), "the options a challenge is elaborated with");
        });
    }

    #endregion

    #region Item Tests

    [Test]
    public void TheTextsOfACheckItemTakeNoneOfItTest()
    {
        var challenge = ProofLangRuns.Challenge(ProofLangRuns.CHALLENGE).Value!;

        Assert.Multiple(() =>
        {
            foreach (var construct in CONSTRUCTS)
            {
                Assert.That(ProofLangRuns.Module(construct).IsAccepted, Is.True, $"a module takes it: {ProofLangRuns.Shown(construct)}");
                Assert.That(ProofLangRuns.Challenge(construct + "\n" + ProofLangRuns.CHALLENGE).IsAccepted, Is.False, $"a challenge does not: {ProofLangRuns.Shown(construct)}");
                Assert.That(ProofLangRuns.Challenge(ProofLangRuns.CHALLENGE + "\n" + construct).IsAccepted, Is.False, $"a challenge does not: {ProofLangRuns.Shown(construct)}");
                Assert.That(ProofLangSanitizer.Solution(challenge, construct + "\n" + ProofLangRuns.DECLARATION).IsAccepted, Is.False, $"a solution does not: {ProofLangRuns.Shown(construct)}");
                Assert.That(ProofLangSanitizer.Solution(challenge, ProofLangRuns.DECLARATION + "\n" + construct).IsAccepted, Is.False, $"a solution does not: {ProofLangRuns.Shown(construct)}");
            }
        });
    }

    [Test]
    public void NativeEvaluationIsRefusedInAModuleAloneTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Solution("by native_decide").IsAccepted, Is.True, "a solution's native evaluation is its policy's to judge, as before");
            Assert.That(ProofLangRuns.Solution("by decide +native").IsAccepted, Is.True);
            foreach (var name in ProofLangModuleWords.NATIVE)
                ProofLangRuns.Refused(ProofLangRuns.Module($"def f := by exact Lean.{name}").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, $"Lean.{name}");

            Assert.That(ProofLangRuns.Module("def nativeDecide := 1\ndef f := Foo.native_decide_of").IsAccepted, Is.True, "a name that only starts like one passes");
        });
    }

    [Test]
    public void ASolutionSetsOnlyTheOptionsEveryTextMaySetTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var option in new[] { "autoImplicit false", "maxHeartbeats 400000", "linter.style.longLine false", "synthInstance.maxHeartbeats 20000" })
            {
                ProofLangRuns.Refused(ProofLangRuns.Solution($"by\n  set_option {option} in simp").Refusal, ProofRefusalCodes.OPTION_NOT_ALLOWED, 2, option.Split(' ')[0]);
                Assert.That(ProofLangRuns.Module($"set_option {option} in\ndef f := 1").IsAccepted, Is.True, $"a module may set {option}");
            }
        });
    }

    #endregion
}
