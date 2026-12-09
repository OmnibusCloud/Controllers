using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The parameters through which a tactic would take code of the text, each refused in a proof, beside the ordinary use
/// of the same tactic next to it: linarith's oracle, preprocessors and discharger, Aesop's rule builder <c>tactic</c>, a
/// configuration given otherwise than by named fields, and the field or flag <c>native</c>; and a namespace made the scope
/// whose leading parts are a namespace no text may open.
/// </summary>
internal static class ProofLangCorpusTacticParameters
{
    #region Constants

    private const string COMMAND = ProofRefusalCodes.COMMAND_NOT_ALLOWED;
    private const string ATTRIBUTE = ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED;

    #endregion

    #region Functions

    /// <summary>The cases.</summary>
    /// <returns>One case an idea.</returns>
    public static IEnumerable<ProofLangCase> Cases()
    {
        return Linarith().Concat(Aesop()).Concat(Configurations()).Concat(Native()).Concat(Namespaces());
    }

    #endregion

    #region Tools

    private static IEnumerable<ProofLangCase> Linarith()
    {
        yield return Solution("linarith given an oracle", "by\n  linarith (oracle := \u27e8fun _ _ => pure {}\u27e9)", COMMAND, 2, "oracle");
        yield return Solution("nlinarith given preprocessors", "by\n  nlinarith (preprocessors := [])", COMMAND, 2, "preprocessors");
        yield return Solution("linarith given a discharger", "by\n  linarith (discharger := by ring1)", COMMAND, 2, "discharger");
        yield return Solution("the discharger's other spelling, to the bang form", "by\n  linarith! (disch := ring1)", COMMAND, 2, "disch");
        yield return Solution("an oracle behind a bang apart and a flag", "by\n  nlinarith ! +splitNe (oracle := x)", COMMAND, 2, "oracle");
        yield return Solution("an oracle to the form that suggests", "by\n  linarith? (oracle := .fourierMotzkin)", COMMAND, 2, "oracle");
        yield return Solution("an oracle on the next line", "by\n  linarith\n    (oracle := .fourierMotzkin) [h]", COMMAND, 3, "oracle");
        yield return Solution("an oracle as a field of the configuration", "by\n  linarith (config := { oracle := .fourierMotzkin })", COMMAND, 2, "oracle");
        yield return Solution("preprocessors as a field behind another", "by\n  nlinarith (config :=\n    { splitNe := true, preprocessors := [] })", COMMAND, 3, "preprocessors");
        yield return Solution("a discharger as a field given by its name alone", "by\n  linarith (config := { discharger })", COMMAND, 2, "discharger");
        yield return Solution("linarith and nlinarith with their facts", "by\n  linarith [h, sq_nonneg n]\n  nlinarith only [h]", ProofLangCase.ACCEPTED);
        yield return Solution("linarith with a flag and a configuration of named fields", "by\n  linarith +splitNe (config := { splitHypotheses := false }) [h]", ProofLangCase.ACCEPTED);
        yield return Solution("an argument named oracle outside linarith", "by\n  exact foo (oracle := x)", ProofLangCase.ACCEPTED);
        yield return Solution("the dischargers of simp and field_simp", "by\n  simp (discharger := positivity) [h]\n  field_simp (disch := norm_num1)", ProofLangCase.ACCEPTED);
    }

    private static IEnumerable<ProofLangCase> Aesop()
    {
        yield return Solution("a rule of aesop built as a tactic", "by\n  aesop (add safe tactic t)", COMMAND, 2, "tactic");
        yield return Solution("a tactic rule with a priority, to the form that suggests", "by\n  aesop? (add norm 5 tactic t)", COMMAND, 2, "tactic");
        yield return Solution("a tactic rule behind another rule", "by\n  aesop (add safe apply foo, norm -1 tactic t)", COMMAND, 2, "tactic");
        yield return Solution("a tactic rule in a list of rules", "by\n  aesop (add safe [apply foo, tactic t])", COMMAND, 2, "tactic");
        yield return Solution("a tactic rule given a tactic block", "by\n  aesop (add safe tactic (by simp))", COMMAND, 2, "tactic");
        yield return Solution("a tactic rule in a clause behind another clause", "by\n  aesop (erase foo)\n    (add safe tactic t)", COMMAND, 3, "tactic");
        yield return Solution("a tactic rule to a tactic built on aesop's clauses", "by\n  aesop_cat (add safe tactic t)", COMMAND, 2, "tactic");
        yield return Solution("a tactic rule to finiteness", "by\n  finiteness (add safe tactic t) [h]", COMMAND, 2, "tactic");
        yield return Solution("aesop with other builders, an erased rule, options of named fields",
            "by\n  aesop (add safe apply foo) (add norm simp bar) (erase baz)\n    (config := { maxRuleApplications := 500 }) (simp_config := { zeta := false })", ProofLangCase.ACCEPTED);
        yield return Solution("conv's tactic block", "by\n  conv_lhs =>\n    tactic => ring_nf", ProofLangCase.ACCEPTED);
        yield return Solution("Aesop's attribute with the tactic builder, on a definition of the proof", ProofLangRuns.DECLARATION + "\nwhere\n  @[aesop safe tactic] t : Nat := 0", ATTRIBUTE, 3, "tactic");
        yield return Solution("Aesop's attribute on a solution's declaration", "@[aesop safe tactic] " + ProofLangRuns.DECLARATION, ATTRIBUTE, 1, "@[");
        yield return Module("Aesop's attribute with the tactic builder, in a module", "@[aesop safe tactic] def t : Nat := 0", ATTRIBUTE, 1, "aesop");
        yield return Module("Aesop's command that adds rules, in a module", "add_aesop_rules safe tactic t", COMMAND, 1, "add_aesop_rules");
    }

    private static IEnumerable<ProofLangCase> Configurations()
    {
        yield return Solution("decide made native without the word", "by\n  decide (config := \u27e8false, true, true, false\u27e9)", COMMAND, 2, "config");
        yield return Solution("a configuration that is a name", "by\n  decide (config := c)", COMMAND, 2, "config");
        yield return Solution("a configuration in parentheses", "by\n  decide (config := ({ kernel := true }))", COMMAND, 2, "config");
        yield return Solution("a configuration from a source", "by\n  decide (config := { c with kernel := true })", COMMAND, 2, "with");
        yield return Solution("a configuration whose other fields are left to two dots", "by\n  simp (config := { zeta := false, .. })", COMMAND, 2, ".");
        yield return Solution("an anonymous constructor as a field's value", "by\n  simp (config := { zeta := false, ground := \u27e8\u27e9 })", COMMAND, 2, "\u27e8");
        yield return Solution("Aesop's simp configuration that is a name", "by\n  aesop (simp_config := c)", COMMAND, 2, "simp_config");
        yield return Solution("configurations of named fields, empty or not", "by\n  simp (config := { zeta := false, decide := true }) [h]\n  decide (config := { kernel := true })\n  omega (config := {})", ProofLangCase.ACCEPTED);
        yield return Solution("an argument named config of a term", "by\n  exact f (cfg := c) (config' := d)", ProofLangCase.ACCEPTED);
    }

    private static IEnumerable<ProofLangCase> Native()
    {
        yield return Solution("decide asked to evaluate natively", "by\n  decide +native", COMMAND, 2, "native");
        yield return Solution("the flag switched off", "by\n  decide -native", COMMAND, 2, "native");
        yield return Solution("native as an item", "by\n  decide (native := true)", COMMAND, 2, "native");
        yield return Solution("native as an item by the structure's name", "by\n  decide (Lean.Parser.Tactic.DecideConfig.native := true)", COMMAND, 2, "Lean.Parser.Tactic.DecideConfig.native");
        yield return Solution("native as a field", "by\n  decide (config := { kernel := false, native := true })", COMMAND, 2, "native");
        yield return Solution("native as a field given by a local name alone", "by\n  have native : Bool := true\n  decide (config := { native })", COMMAND, 3, "native");
        yield return Solution("inclusion made native", "by\n  inclusion +native", COMMAND, 2, "native");
        yield return Solution("decide with its other flags", "by\n  decide +kernel +revert", ProofLangCase.ACCEPTED);
        yield return Solution("native_decide, which the policy of axioms holds", "by\n  native_decide", ProofLangCase.ACCEPTED);
        yield return Solution("a field native read, not set", "by\n  exact h.native", ProofLangCase.ACCEPTED);
    }

    private static IEnumerable<ProofLangCase> Namespaces()
    {
        yield return Module("Qq entered through a namespace inside it", "namespace Qq.X\nend Qq.X", COMMAND, 1, "Qq.X");
        yield return Module("Qq entered through a namespace two parts inside it", "namespace Qq.X.Y\nend Qq.X.Y", COMMAND, 1, "Qq.X.Y");
        yield return Module("a namespace of Qq's opened inside a scope, not entered", "namespace Foo\nopen Qq.Impl\nend Foo", ProofLangCase.ACCEPTED);
        yield return Module("a namespace whose last part is Qq", "namespace Foo.Qq\nend Foo.Qq", ProofLangCase.ACCEPTED);
        yield return Module("the reader's namespace entered through one inside it", "namespace ProofWidgets.Jsx.Html\nend ProofWidgets.Jsx.Html", COMMAND, 1, "ProofWidgets.Jsx.Html");
        yield return Module("its last part entered through one inside it, inside its first", "namespace ProofWidgets\nnamespace Jsx.Html\nend Jsx.Html\nend ProofWidgets", COMMAND, 2, "Jsx.Html");
        yield return Module("a namespace inside the reader's first part", "namespace ProofWidgets.Html.Jsxs\nend ProofWidgets.Html.Jsxs", ProofLangCase.ACCEPTED);
    }

    private static ProofLangCase Solution(string idea, string text, string expect, int line = 0, string construct = "")
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Solution, text, expect, line, construct);
    }

    private static ProofLangCase Module(string idea, string text, string expect, int line = 0, string construct = "")
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Module, text, expect, line, construct);
    }

    #endregion
}
