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
    [TestCase("\"by_elabq\"", false)]
    [TestCase("\"+x\"", false)]
    [TestCase("\"a+b\"", false)]
    [TestCase("\".x\"", false)]
    [TestCase("\"\u2211i\"", false)]
    [TestCase("\"\u2264_\"", false)]
    [TestCase("\"!x\"", false)]
    [TestCase("\"1a\"", false)]
    [TestCase("\"x+\"", true)]
    [TestCase("\"x}\"", true)]
    [TestCase("\"foo!\"", true)]
    [TestCase("\"edist_{\"", true)]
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
            Assert.That(ProofLangWords.ATTRIBUTES, Is.EquivalentTo(new[] { "simp", "instance", "reducible", "implicit_reducible", "expose", "fun_prop", "mk_iff", "nolint", "ext" }));
            Assert.That(ProofLangWords.ATTRIBUTES.Intersect(ProofLangWords.REFUSED_ATTRIBUTES), Is.Empty, "no attribute refused in every text is let in");
            Assert.That(ProofLangModuleWords.COMMANDS.Intersect(ProofLangWords.REFUSED), Is.EquivalentTo(new[] { "import", "notation", "notation3" }),
                "of the refused words only those a module holds as commands of its own");
            Assert.That(ProofLangModuleWords.COMMANDS.Except(ProofLangWords.COMMANDS), Is.Empty, "every command of a module starts a command");
            Assert.That(ProofLangModuleWords.DECLARATION_MODIFIERS.Concat(ProofLangModuleWords.SCOPE_MODIFIERS).Concat(ProofLangModuleWords.SECTION_MODIFIERS),
                Has.None.EqualTo("meta").And.None.EqualTo("unsafe").And.None.EqualTo("partial").And.None.EqualTo("nonrec"));
            Assert.That(ProofLangModuleWords.OPTIONS, Is.EquivalentTo(ProofInputLimits.CHALLENGE_OPTIONS), "the options a challenge is elaborated with");
            Assert.That(ProofLangModuleWords.CEILINGS.Keys.Concat(ProofLangModuleWords.FLAGS), Is.EquivalentTo(ProofInputLimits.CHALLENGE_OPTIONS), "a ceiling for every count");
            Assert.That(ProofLangModuleWords.CEILINGS["maxRecDepth"], Is.EqualTo(10_000L));
            Assert.That(ProofLangModuleWords.CEILINGS["maxSynthPendingDepth"], Is.EqualTo(10L));
            Assert.That(ProofLangModuleWords.TACTICS, Is.EquivalentTo(new[] { "volume_tac", "infer_instance" }));
            Assert.That(ProofLangModuleWords.NATIVE, Is.EquivalentTo(new[] { "native_decide", "native", "nativeEqTrue" }), "the names that exist at the profiles' revisions");
            Assert.That(ProofLangScopedRunners.NAMESPACES, Is.EqualTo(new[] { "Qq" }));
            Assert.That(ProofLangWords.REFUSED, Does.Contain("by_elabq").And.Contain("run_tacq"), "Qq's twins of the runners, in every text");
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
    public void NativeEvaluationByNameIsRefusedInAModuleAloneTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangRuns.Solution("by native_decide").IsAccepted, Is.True, "a solution's native evaluation is its policy's to judge, as before");
            foreach (var form in new[] { "decide +native", "decide (native := true)", "decide (config := { native := true })" })
            {
                Assert.That(ProofLangRuns.Solution($"by {form}").IsAccepted, Is.True, $"{form}: the policy of axioms holds it in a solution, as it holds native_decide");
                ProofLangRuns.Refused(ProofLangRuns.Module($"def k : 10 < 20 := by {form}").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "decide");
            }

            ProofLangRuns.Refused(ProofLangRuns.Module("def c : Lean.Parser.Tactic.DecideConfig := { native := true }").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "native");
            ProofLangRuns.Refused(ProofLangRuns.Solution("by decide (config := \u27e8false, true, true, false\u27e9)").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "config");
            foreach (var name in ProofLangModuleWords.NATIVE)
                ProofLangRuns.Refused(ProofLangRuns.Module($"def f := Foo.{name}").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, $"Foo.{name}");

            ProofLangRuns.Refused(ProofLangRuns.Module("def f := Lean.Meta.nativeEqTrue").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "Lean.Meta.nativeEqTrue");
            ProofLangRuns.Refused(ProofLangRuns.Module("def k : 10 < 20 := by native_decide").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "native_decide");

            Assert.That(ProofLangRuns.Module("def nativeDecide := 1\ndef f := Foo.native_decide_of").IsAccepted, Is.True, "a name that only starts like one passes");
        });
    }

    [Test]
    public void AnItemOpensNoNamespaceWhoseSyntaxRunsTheTextsCodeTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var entry in new[] { "Qq", "Nat Qq", "scoped Qq" })
                Assert.That(ProofLangSanitizer.Open(entry).Refusal?.Code, Is.EqualTo(ProofRefusalCodes.COMMAND_NOT_ALLOWED), entry);

            Assert.That(ProofLangSanitizer.Open("_root_.Qq").IsAccepted, Is.False, "an entry names no namespace from the root");
            Assert.That(ProofLangSanitizer.Open("Qq.Impl").IsAccepted, Is.True, "a namespace of Qq's that is not Qq");
            Assert.That(ProofLangSanitizer.Open("Nat Real").IsAccepted, Is.True);
            ProofLangRuns.Refused(ProofLangRuns.Solution("by_elabq pure q(1)").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "by_elabq");
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  run_tacq pure ()").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "run_tacq");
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
