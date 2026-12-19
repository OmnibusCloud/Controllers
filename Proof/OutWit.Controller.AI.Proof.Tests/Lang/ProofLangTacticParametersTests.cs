using System.Diagnostics;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Tests.Mock;

namespace OutWit.Controller.AI.Proof.Tests.Lang;

/// <summary>
/// The parameters through which a tactic would take code of the text (the corpus holds each refusal and the honest use
/// beside it): the lists held to what their documentation says, the order of a parameter's fault among the other rules'
/// faults, and a reading in a time linear in the text's length.
/// </summary>
[TestFixture]
public sealed class ProofLangTacticParametersTests
{
    #region Constants

    private const int NESTED = 20_000;

    #endregion

    #region Lists Tests

    [Test]
    public void TheListsAreWhatTheirDocumentationSaysTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofLangTacticParameters.LINARITH, Is.EquivalentTo(new[] { "linarith", "linarith!", "linarith?", "linarith?!", "nlinarith", "nlinarith!" }),
                "the tactics of linarith's frontend at the profiles' revision of Mathlib");
            Assert.That(ProofLangTacticParameters.LINARITH_CODE, Is.EquivalentTo(new[] { "oracle", "preprocessors", "discharger", "disch" }));
            Assert.That(ProofLangTacticParameters.CONFIGURATIONS, Is.EquivalentTo(new[] { "config", "simp_config" }));
            Assert.That(ProofLangTacticParameters.FIELDS, Is.EquivalentTo(new[] { "oracle", "preprocessors", "discharger" }), "native evaluation is the policy of axioms' to hold");
            Assert.That((ProofLangTacticParameters.TACTIC_BUILDER, ProofLangTacticParameters.RULE_CLAUSE), Is.EqualTo(("tactic", "add")));
            Assert.That(ProofLangWords.REFUSED.Intersect(ProofLangTacticParameters.LINARITH.Concat(ProofLangTacticParameters.FIELDS)), Is.Empty,
                "the tactics and the fields stay words a text may hold in their ordinary use");
        });
    }

    #endregion

    #region Order Tests

    [Test]
    public void TheFirstFaultOfAProofIsTheOneThatStandsFirstTest()
    {
        Assert.Multiple(() =>
        {
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  decide (config := c)\n  linarith (oracle := x)").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "config");
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  linarith (oracle := x)\n  decide (config := c)").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "oracle");
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  run_tac pure ()\n  decide (config := c)").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "run_tac");
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  decide (config := c)\n  run_tac pure ()").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "config");
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  aesop (add safe tactic t)\n  exact f \"a{b\"").Refusal, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "tactic");
            ProofLangRuns.Refused(ProofLangRuns.Solution("by\n  exact f \"a{b\"\n  aesop (add safe tactic t)").Refusal, ProofRefusalCodes.SYNTAX_ERROR, 2, "\"a{b\"");
        });
    }

    #endregion

    #region Time Tests

    [Test]
    public void NestedConfigurationsAndClausesAreReadInATimeLinearInTheTextTest()
    {
        var configurations = "theorem foo : True := by\n  simp " + string.Concat(Enumerable.Repeat("(config := { a := ", NESTED)) + "1" + string.Concat(Enumerable.Repeat(" })", NESTED));
        var clauses = "theorem foo : True := by\n  aesop " + string.Concat(Enumerable.Repeat("(add safe apply (", NESTED)) + "f" + string.Concat(Enumerable.Repeat("))", NESTED));
        var watch = Stopwatch.StartNew();

        var configured = ProofLangTacticParameters.First(ProofLangLexer.Read(configurations));
        var added = ProofLangTacticParameters.First(ProofLangLexer.Read(clauses));
        var tactic = ProofLangTacticParameters.First(ProofLangLexer.Read(clauses.Replace("(f)", "(tactic)")));

        Assert.Multiple(() =>
        {
            Assert.That((configured, added), Is.EqualTo(((ProofLangFault?)null, (ProofLangFault?)null)), "named fields and other builders, however deep");
            Assert.That(tactic?.Line, Is.EqualTo(2), "the builder at the bottom of every clause");
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)), "a quadratic reading of 20,000 nested brackets takes far longer");
        });
    }

    #endregion
}
