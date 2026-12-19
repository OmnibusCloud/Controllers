using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Modules of a <c>replay</c> challenge, each broken in one way, with the honest shapes beside
/// them: imports and where they stand, the commands a module may hold, what may stand before
/// one, and the scopes it opens and closes.
/// </summary>
internal static class ProofLangCorpusModules
{
    #region Constants

    private const string THEOREM = "theorem a : True := sorry";

    #endregion

    #region Functions

    /// <summary>The cases.</summary>
    /// <returns>One case an idea.</returns>
    public static IEnumerable<ProofLangCase> Cases()
    {
        const string command = ProofRefusalCodes.COMMAND_NOT_ALLOWED;
        const string attribute = ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED;
        const string syntax = ProofRefusalCodes.SYNTAX_ERROR;

        yield return Module("imports, a definition and two theorems", "import Mathlib\nimport Statements\n\nnoncomputable def f (x : Nat) : Nat := x\n\ntheorem a : f 0 = 0 := sorry\ntheorem b : True := by sorry\n", ProofLangCase.ACCEPTED);
        yield return Module("no command at all", "-- nothing yet\n", ProofLangCase.ACCEPTED);
        yield return Module("universes, variables and an opened namespace", "universe u\nvariable (\u03b1 : Type u)\nopen Nat\n" + THEOREM, ProofLangCase.ACCEPTED);
        yield return Module("a documentation of the module, and one of a definition", "/-! Statements. -/\n/-- The identity. -/\ndef f (x : Nat) : Nat := x\n", ProofLangCase.ACCEPTED);
        yield return Module("nested namespaces and a section", "namespace A\nnamespace B.C\nsection S\n" + THEOREM + "\nend S\nend B.C\nend A\n", ProofLangCase.ACCEPTED);
        yield return Module("a namespace opened inside a statement", "theorem a : (open Nat in 0 = 0) := sorry", ProofLangCase.ACCEPTED);

        yield return Module("an import in the middle", "import Mathlib\n" + THEOREM + "\nimport Statements", command, 3, "import");
        yield return Module("an import nobody allowed", "import Mathlib\nimport Evil.Module", command, 2, "Evil.Module");
        yield return Module("an import of a module whose name only starts like an allowed one", "import Mathlib.Evil", command, 1, "Mathlib.Evil");
        yield return Module("two modules behind one import", "import Mathlib Statements", syntax, 1, "Statements");
        yield return Module("an import without a module", "import\n" + THEOREM, syntax, 1, "import");
        yield return Module("an import inside a statement cuts the theorem short", "theorem a : (import Mathlib) := sorry", ProofRefusalCodes.CHALLENGE_INVALID, 1, "(");
        yield return Module("a public import outside the module system", "public import Mathlib", command, 1, "public");
        yield return Module("the word that makes a file a module of the module system, then an import", "module\nimport Mathlib", ProofLangCase.ACCEPTED);

        yield return Module("a definition with an attribute of the list", "@[simp] def f : Nat := 1", ProofLangCase.ACCEPTED);
        yield return Module("a theorem with an attribute of the list", "@[simp] " + THEOREM, ProofLangCase.ACCEPTED);
        yield return Module("an attribute of no list on a definition inside a definition", "def f : Nat := g\nwhere\n  @[inline] g : Nat := 0", attribute, 3, "inline");
        yield return Module("a private definition", "private def f : Nat := 1", ProofLangCase.ACCEPTED);
        yield return Module("a noncomputable theorem", "noncomputable " + THEOREM, command, 1, "noncomputable");
        yield return Module("a protected noncomputable definition", "protected noncomputable def f : Nat := 1", ProofLangCase.ACCEPTED);
        yield return Module("a namespace opened for one theorem", "open Nat in\n" + THEOREM, ProofLangCase.ACCEPTED);
        yield return Module("an allowed option set for one definition", "set_option linter.unusedVariables false in\ndef f := 1", ProofLangCase.ACCEPTED);
        yield return Module("an option nobody listed set for one definition", "set_option pp.all true in\ndef f := 1", ProofRefusalCodes.OPTION_NOT_ALLOWED, 1, "pp.all");

        yield return Module("an instance", "instance : Inhabited Nat := \u27e80\u27e9", ProofLangCase.ACCEPTED);
        yield return Module("an abbreviation", "abbrev f : Nat := 1", ProofLangCase.ACCEPTED);
        yield return Module("a structure", "structure P where\n  x : Nat", ProofLangCase.ACCEPTED);
        yield return Module("an allowed option set by a command", "set_option linter.unusedVariables false", ProofLangCase.ACCEPTED);
        yield return Module("an option nobody listed set by a command", "set_option pp.all true", ProofRefusalCodes.OPTION_NOT_ALLOWED, 1, "pp.all");
        yield return Module("attributes of the list set by a command", THEOREM + "\nattribute [simp] a", ProofLangCase.ACCEPTED);
        yield return Module("an axiom", "axiom a : False", command, 1, "axiom");
        yield return Module("a command of a hash sign", THEOREM + "\n#print axioms a", command, 2, "#print");
        yield return Module("a notation", "notation \"\u2135\" => Nat", ProofLangCase.ACCEPTED);
        yield return Module("an example", "example : True := trivial", command, 1, "example");
        yield return Module("a lemma", "lemma a : True := sorry", command, 1, "lemma");

        yield return Module("a theorem with a proof", "theorem a : True := trivial", ProofRefusalCodes.CHALLENGE_INVALID, 1, "trivial");
        yield return Module("a theorem whose proof ends with the sorry of a step", "theorem a : True := by have h : True := sorry", ProofRefusalCodes.CHALLENGE_INVALID, 1, "have");
        yield return Module("a theorem with a let at the top of its statement", "theorem a : let x := 1; x = 1 := sorry\ntheorem b : True := sorry", ProofLangCase.ACCEPTED);
        yield return Module("a theorem with a let at the top of its statement and a proof", "theorem a : let x := 1; x = 1 := by simp", ProofRefusalCodes.CHALLENGE_INVALID, 1, "simp");
        yield return Module("a theorem with a default value of a binder, and a definition with a let", "theorem a (n : Nat := 0) : n = n := sorry\ndef f : Nat := let x := 1; x", ProofLangCase.ACCEPTED);
        yield return Module("the number of elements of a finite set in a statement", "theorem a (s : Finset Nat) : #s = #s := sorry", ProofLangCase.ACCEPTED);
        yield return Module("a theorem with a proof before another theorem", "theorem a : True := trivial\ntheorem b : True := sorry", ProofRefusalCodes.CHALLENGE_INVALID, 1, "trivial");
        yield return Module("a theorem without a name", "theorem : True := sorry", syntax, 1, "theorem");
        yield return Module("text before the first command", "foo bar\n" + THEOREM, syntax, 1, "foo");

        yield return Module("an end without an opening", THEOREM + "\nend", syntax, 2, "end");
        yield return Module("an end of another name", "namespace A\n" + THEOREM + "\nend B", syntax, 3, "end");
        yield return Module("an end without the name of its namespace", "namespace A\n" + THEOREM + "\nend", syntax, 3, "end");
        yield return Module("an end with a name for a section without one", "section\n" + THEOREM + "\nend S", syntax, 3, "end");
        yield return Module("an end of an outer namespace before the inner one", "namespace A\nnamespace B\nend A", syntax, 3, "end");
        yield return Module("one end too many", "namespace A\nend A\nend A", syntax, 3, "end");
        yield return Module("a namespace without a name", "namespace\n" + THEOREM, syntax, 1, "namespace");
        yield return Module("a namespace left open at the end", "namespace A\n" + THEOREM, ProofLangCase.ACCEPTED);
    }

    #endregion

    #region Tools

    private static ProofLangCase Module(string idea, string text, string expect, int line = 0, string construct = "")
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Module, text, expect, line, construct);
    }

    #endregion
}
