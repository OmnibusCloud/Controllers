using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The options a text may set: a closed list. An option of the list passes wherever a proof
/// sets one; every other option is refused wherever it is set, whatever it is.
/// </summary>
[TestFixture]
public sealed class ProofLangOptionTests
{
    #region Constants

    private const int OPTIONS = 10;
    private const string HEAD = "theorem foo (n : Nat) : n + 0 = n :=";
    private const string CODE = ProofRefusalCodes.OPTION_NOT_ALLOWED;

    /// <summary>
    /// Options that stay out of the list whatever is measured: the limits of the check, what
    /// changes how a text is read or how the kernel checks, traces and profiles, a few that
    /// only print or read the machine's state; and two that no proof of Mathlib sets.
    /// </summary>
    private static readonly string[] KEPT_OUT =
    [
        "maxHeartbeats", "synthInstance.maxHeartbeats", "maxRecDepth", "maxSynthPendingDepth", "synthInstance.maxSize", "exponentiation.threshold", "Elab.async",
        "debug.skipKernelTC", "debug.byAsSorry", "trace.Meta.synthInstance", "trace.profiler", "trace.profiler.serve", "trace.profiler.output", "profiler",
        "profiler.threshold", "doc.verso", "autoImplicit", "relaxedAutoImplicit", "hygiene", "quotPrecheck", "pp.all", "pp.proofs", "diagnostics", "linter.all",
        "linter.unusedVariables.funArgs", "backward.privateInPublic", "allowUnsafeReducibility", "compiler.extract_closed", "bootstrap.genMatcherCode", "smartUnfolding",
        "Elab.inServer", "says.verify", "contrapose.negate_iff", "linter.unreachableTactic"
    ];

    #endregion

    #region List Tests

    [Test]
    public void TheListIsTenOptionsEachAPlainNameOfSeveralPartsTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangOptions.ALLOWED, Has.Count.EqualTo(OPTIONS));
            foreach (var option in ProofLangOptions.ALLOWED)
            {
                Assert.That(ProofLangSanitizer.Name(option).IsAccepted, Is.True, $"{option} is a plain name");
                Assert.That(option, Does.Contain('.'), $"{option} names its family");
            }
        });
    }

    [Test]
    public void NoOptionOfTheListIsALimitATraceOrAChangeOfTheReadingTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var option in ProofLangOptions.ALLOWED)
            {
                var parts = option.Split('.');
                Assert.That(parts[^1], Is.Not.EqualTo("maxHeartbeats").And.Not.EqualTo("maxRecDepth").And.Not.EqualTo("maxSynthPendingDepth").And.Not.EqualTo("maxSize").And.Not.EqualTo("threshold"), $"{option}: a limit");
                Assert.That(parts[0], Is.Not.EqualTo("debug").And.Not.EqualTo("trace").And.Not.EqualTo("profiler").And.Not.EqualTo("doc").And.Not.EqualTo("pp").And.Not.EqualTo("Elab")
                    .And.Not.EqualTo("compiler").And.Not.EqualTo("bootstrap").And.Not.EqualTo("diagnostics"), $"{option}: a family that stays out");
            }

            Assert.That(ProofLangOptions.ALLOWED.Intersect(KEPT_OUT), Is.Empty);
        });
    }

    #endregion

    #region Text Tests

    [Test]
    public void AnOptionOfTheListMayBeSetWhereverAProofSetsOneTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var option in ProofLangOptions.ALLOWED)
            {
                Assert.That(ProofLangRuns.Solution($"{HEAD} by\n  set_option {option} false in\n  simp").Refusal, Is.Null, $"{option} inside a tactic block");
                Assert.That(ProofLangRuns.Solution($"by\n  set_option {option} true in simp").Refusal, Is.Null, $"{option} inside a proof body");
                Assert.That(ProofLangRuns.Solution($"{HEAD}\n  set_option {option} false in rfl").Refusal, Is.Null, $"{option} inside a term");
                Assert.That(ProofLangRuns.Challenge($"theorem foo : (set_option {option} false in True) := sorry").Refusal, Is.Null, $"{option} inside a statement");
            }
        });
    }

    [Test]
    public void AnOptionOutsideTheListIsRefusedWhereverItIsSetTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var option in KEPT_OUT)
            {
                ProofLangRuns.Refused(ProofLangRuns.Solution($"{HEAD} by\n  set_option {option} 0 in\n  simp").Refusal, CODE, 2, option);
                ProofLangRuns.Refused(ProofLangRuns.Solution($"{HEAD}\n  set_option {option} true in rfl").Refusal, CODE, 2, option);
                ProofLangRuns.Refused(ProofLangRuns.Solution($"set_option {option} 0 in\n{ProofLangRuns.DECLARATION}").Refusal, CODE, 1, option);
                ProofLangRuns.Refused(ProofLangRuns.Solution($"{ProofLangRuns.DECLARATION}\nset_option {option} 0").Refusal, CODE, 2, option);
                ProofLangRuns.Refused(ProofLangRuns.Challenge($"theorem foo : (set_option {option} 0 in True) := sorry").Refusal, CODE, 1, option);
                ProofLangRuns.Refused(ProofLangRuns.Module($"set_option {option} 0 in\ntheorem a : True := sorry").Refusal, CODE, 1, option);
                ProofLangRuns.Refused(ProofLangRuns.Module($"theorem a : True := sorry\nset_option {option} 0").Refusal, CODE, 2, option);
            }
        });
    }

    [Test]
    public void AnOptionIsOfTheListOnlyAsTheListWritesItTest()
    {
        const string allowed = "linter.unusedVariables";

        Assert.Multiple(() =>
        {
            Assert.That(ProofLangOptions.ALLOWED, Does.Contain(allowed));
            foreach (var written in new[] { "Linter.unusedVariables", "linter.unusedvariables", "linter", "unusedVariables", "linter.unusedVariables.x", "linter.unusedVariables'", "_root_.linter.unusedVariables" })
                ProofLangRuns.Refused(ProofLangRuns.Solution($"by\n  set_option {written} false in simp").Refusal, CODE, 2, written);

            // A part between guillemets is the same name to Lean; the list takes a name only as it writes it.
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  set_option \u00ablinter\u00bb.unusedVariables false in simp").Refusal, CODE, 2, "\u00ablinter\u00bb.unusedVariables");
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  set_option \u00ablinter.unusedVariables\u00bb false in simp").Refusal, CODE, 2, "\u00ablinter.unusedVariables\u00bb");

            // The word without a name behind it sets nothing a list could hold.
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  set_option 5 in simp").Refusal, CODE, 2, "set_option");
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  set_option (linter.unusedVariables) false in simp").Refusal, CODE, 2, "set_option");
            ProofLangRuns.Refused(ProofLangRuns.Solution("by simp\n  set_option").Refusal, CODE, 2, "set_option");

            // A comment between the word and the name is no part of either.
            Assert.That(ProofLangRuns.Solution($"by\n  set_option /- a -/ {allowed} false in simp").Refusal, Is.Null);
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  set_option /- linter.unusedVariables -/ pp.all true in simp").Refusal, CODE, 2, "pp.all");

            // The word as a part of a name, or as text, sets nothing.
            Assert.That(ProofLangRuns.Solution("by\n  exact Foo.set_option maxHeartbeats -- set_option maxHeartbeats 0").Refusal, Is.Null);
        });
    }

    #endregion
}
