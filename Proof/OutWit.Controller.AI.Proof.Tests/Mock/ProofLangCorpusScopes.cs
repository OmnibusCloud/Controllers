using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Two readings of scope, each broken in one way, with the honest shape beside it: the words of a
/// statement that own a sign of their own (<c>let</c>, <c>have</c> and their kin at the top level
/// of a statement), and the namespaces whose scoped syntax reads text by rules of its own, which
/// no text may open.
/// </summary>
internal static class ProofLangCorpusScopes
{
    #region Constants

    private const string CODE = ProofRefusalCodes.CHALLENGE_INVALID;
    private const string COMMAND = ProofRefusalCodes.COMMAND_NOT_ALLOWED;
    private const string TERM = "theorem foo (n : Nat) : n + 0 = n := by exact f ";

    #endregion

    #region Functions

    /// <summary>The cases.</summary>
    /// <returns>One case an idea.</returns>
    public static IEnumerable<ProofLangCase> Cases()
    {
        return Owners().Concat(Readers());
    }

    #endregion

    #region Tools

    private static IEnumerable<ProofLangCase> Owners()
    {
        yield return Challenge("two lets of a statement on lines of their own, the sign on a line of its own",
            "theorem foo (r : Nat) (h : r = 2) :\n\n    let a := 10 ^ 3\n    let b := r * a\n\n    b = 2000\n    := by sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("a let under an existential at the top level",
            "theorem foo : \u2203 a b : Nat,\n  let f := fun z \u21a6 a * z + b\n  f 1 = 0 := by sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("a let in the value of a let", "theorem foo : let x := let y := 1; y; x = 1 := sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("a have at the top of the statement", "theorem foo : have h : 1 = 1 := rfl; h = h := sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("letI and haveI at the top of the statement", "theorem foo : letI := 1; haveI := 2; True := by sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("let_fun, let_delayed and let_tmp at the top of the statement",
            "theorem foo : let_fun x := 1; let_delayed y := 2; let_tmp z := 3; x = 1 := sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("a word that only ends a name like let owns no sign", "theorem foo : x.let = 1 := sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("a let between brackets owns no sign at the top level", "theorem foo : (let x := 1; x) = 1 := by have h : True := sorry", CODE, 1, "have");
        yield return Challenge("a have of the proof behind a statement that holds a let", "theorem foo : let x := 1; x = 1 := by have h : True := sorry", CODE, 1, "have");
        yield return Challenge("a proof behind the sign that follows a let's", "theorem foo : let x := 1; x = 1 := by simp", CODE, 1, "simp");
        yield return Challenge("a let and no sign of the statement", "theorem foo : let x := 1; x = x", CODE, 1, "x");
        yield return Challenge("a let without a sign of its own takes the statement's", "theorem foo : let x; x = 1 := sorry", CODE, 1, "sorry");
        yield return Challenge("a let behind the statement's sign", "theorem foo : True := let x := sorry", CODE, 1, "let");
    }

    private static IEnumerable<ProofLangCase> Readers()
    {
        yield return Solution("a namespace whose syntax reads text by its own rules, opened for a tactic", "by\n  open ProofWidgets.Jsx in\n  exact 1", COMMAND, 2, "ProofWidgets.Jsx");
        yield return Solution("that namespace opened scoped", "by\n  open scoped ProofWidgets.Jsx in\n  exact 1", COMMAND, 2, "ProofWidgets.Jsx");
        yield return Solution("its last part, opened behind its first", "by\n  open ProofWidgets in open Jsx in\n  exact 1", COMMAND, 2, "Jsx");
        yield return Solution("that namespace from the root", "by\n  open _root_.ProofWidgets.Jsx in exact 1", COMMAND, 2, "_root_.ProofWidgets.Jsx");
        yield return Solution("its last part between guillemets", "by\n  open ProofWidgets.\u00abJsx\u00bb in exact 1", COMMAND, 2, "ProofWidgets.\u00abJsx\u00bb");
        yield return Solution("that namespace among others", "by\n  open Nat ProofWidgets.Jsx Real in exact 1", COMMAND, 2, "ProofWidgets.Jsx");
        yield return Solution("that namespace opened for one name of it", "by\n  open ProofWidgets.Jsx (jsxText) in exact 1", COMMAND, 2, "ProofWidgets.Jsx");
        yield return Solution("that namespace opened inside a term", TERM + "(open ProofWidgets.Jsx in 1)", COMMAND, 1, "ProofWidgets.Jsx");
        yield return Challenge("that namespace opened inside a statement", "theorem foo : (open ProofWidgets.Jsx in True) := sorry", COMMAND, 1, "ProofWidgets.Jsx");
        yield return Module("that namespace opened by a command of a module", "open ProofWidgets.Jsx\ntheorem a : True := sorry", COMMAND, 1, "ProofWidgets.Jsx");
        yield return Module("that namespace made the scope of a module", "namespace ProofWidgets.Jsx\ntheorem a : True := sorry\nend ProofWidgets.Jsx", COMMAND, 1, "ProofWidgets.Jsx");
        yield return Module("its last part made a scope inside its first", "namespace ProofWidgets\nnamespace Jsx\ntheorem a : True := sorry\nend Jsx\nend ProofWidgets", COMMAND, 2, "Jsx");
        yield return Solution("the namespace around it opened", "by\n  open ProofWidgets in\n  exact 1", ProofLangCase.ACCEPTED);
        yield return Solution("names that only share a part with it", "by\n  open Jsx.Html Foo.Jsx in exact 1", ProofLangCase.ACCEPTED);
        yield return Solution("its last part as a name, not opened", TERM + "Jsx.text 1", ProofLangCase.ACCEPTED);
        yield return Module("other namespaces made scopes and opened", "namespace ProofWidgets.Html\nopen Nat Real\ntheorem a : True := sorry\nend ProofWidgets.Html", ProofLangCase.ACCEPTED);
    }

    private static ProofLangCase Challenge(string idea, string text, string expect, int line = 0, string construct = "")
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Challenge, text, expect, line, construct);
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
