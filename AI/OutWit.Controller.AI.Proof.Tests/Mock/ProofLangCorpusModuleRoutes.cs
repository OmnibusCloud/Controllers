using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The routes by which a module could have Lean run code written in it, or read a refused command where this layer reads
/// text, each refused, beside the honest shape next to it: an atom that ends inside a name, an interpolated string, an
/// antiquotation, a string inside a <c>notation3</c> action, a tactic block that hands a term to code, Qq's syntax, and the
/// options that read files or lift Lean's limits; and the shapes of the allow-list no other case holds.
/// </summary>
internal static class ProofLangCorpusModuleRoutes
{
    #region Constants

    private const string THEOREM = "theorem a : True := sorry";
    private const string COMMAND = ProofRefusalCodes.COMMAND_NOT_ALLOWED;
    private const string ATTRIBUTE = ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED;
    private const string OPTION = ProofRefusalCodes.OPTION_NOT_ALLOWED;
    private const string SYNTAX = ProofRefusalCodes.SYNTAX_ERROR;

    #endregion

    #region Functions

    /// <summary>The cases.</summary>
    /// <returns>One case an idea.</returns>
    public static IEnumerable<ProofLangCase> Cases()
    {
        return Atoms().Concat(Code()).Concat(Tactics()).Concat(Options()).Concat(Shapes());
    }

    #endregion

    #region Tools

    private static IEnumerable<ProofLangCase> Atoms()
    {
        yield return Module("an atom that ends inside a name, and the command it would hide", "notation \"+x\" => 0\ndef f := +xrun_cmd IO.println \"reached\"", COMMAND, 1, "\"+x\"");
        yield return Module("an atom with a name behind a symbol", "notation \"a+b\" => 0", COMMAND, 1, "\"a+b\"");
        yield return Module("an atom with a name behind a dot", "notation \".x\" => 0", COMMAND, 1, "\".x\"");
        yield return Module("an atom with a name behind a big operator", "notation \"\u2211i\" => 0", COMMAND, 1, "\"\u2211i\"");
        yield return Module("an atom of characters of a name that starts no name", "notation \"!x\" => 0", COMMAND, 1, "\"!x\"");
        yield return Module("an atom that ends a name with a symbol, and its use", "notation \"x+\" => 0\ndef f := x+ 1", ProofLangCase.ACCEPTED);
        yield return Module("a string with a brace inside an action of notation3", "notation3 \"big\" (x\"{\"* => foldr (a b => a) 0) => x", SYNTAX, 1, "\"{\"");
        yield return Module("braces at the head's top level of notation3", "notation3 \"big{\" x \"}\" => x", ProofLangCase.ACCEPTED);
    }

    private static IEnumerable<ProofLangCase> Code()
    {
        yield return Module("an interpolated string whose braces an atom could part", "notation \"x}\" => 0\ndef g := s!\"{x}run_cmd IO.println 1 --\"", COMMAND, 2, "s!");
        yield return Module("an interpolated string without a brace", "def g : String := s!\"plain\"", COMMAND, 1, "s!");
        yield return Module("an interpolated message", "def g := m!\"plain\"", COMMAND, 1, "m!");
        yield return Module("an antiquotation in a notation's right-hand side", "notation \"seven\" => $(Lean.quote (7 : Nat))\ntheorem a : seven = 7 := sorry", COMMAND, 1, "$");
        yield return Module("an antiquotation of a name", "notation \"x\" => $y", COMMAND, 1, "$");
        yield return Module("an antiquotation of a hole", "notation \"x\" => $_", COMMAND, 1, "$");
        yield return Module("a nested antiquotation", "notation \"x\" => $$y", COMMAND, 1, "$");
        yield return Module("a splice", "notation \"x\" => f $[y]*", COMMAND, 1, "$");
        yield return Module("the application with a dollar and a blank", "def f := id $ 1", ProofLangCase.ACCEPTED);
        yield return Module("Qq opened for the twins of the refused runners", "open Qq\ndef g : Nat := 1", COMMAND, 1, "Qq");
        yield return Module("Qq made the scope", "namespace Qq\nend Qq", COMMAND, 1, "Qq");
        yield return Module("Qq opened for one definition, from the root", "open _root_.Qq in\ndef g : Nat := 1", COMMAND, 1, "_root_.Qq");
        yield return Module("Qq's term that runs the text's code", "def g : Nat := by_elabq pure q(1)", COMMAND, 1, "by_elabq");
        yield return Module("a namespace of Qq's that is not Qq", "open Qq.Impl\ndef g : Nat := 1", ProofLangCase.ACCEPTED);
    }

    private static IEnumerable<ProofLangCase> Tactics()
    {
        yield return Module("decide made native without the word", "def k : 10 < 20 := by decide (config := \u27e8false, true, true, false\u27e9)", COMMAND, 1, "decide");
        yield return Module("an oracle of linarith that runs the text's code", "def f (x : Nat) (h : 0 < x) (h' : x < 0) : False := by\n  linarith (oracle := \u27e8fun _ _ => pure {}\u27e9)", COMMAND, 2, "linarith");
        yield return Module("a definition of the text run by aesop as a tactic", "def h (p : Prop) : p := by aesop (add safe tactic t)", COMMAND, 1, "aesop");
        yield return Module("plausible evaluating the text's definitions", "def p : \u2200 n : Nat, n = n := by plausible", COMMAND, 1, "plausible");
        yield return Module("trace evaluating a term of the text", "def p : True := by trace f; trivial", COMMAND, 1, "trace");
        yield return Module("a tactic of the list with an argument", "structure P (n : Nat := by volume_tac x) where\n  y : Nat", COMMAND, 1, "x");
        yield return Module("a tactic of the list with a second tactic", "def f : Nat := by infer_instance; rfl", COMMAND, 1, ";");
        yield return Module("an instance argument's default by its tactic", "def f [i : Inhabited Nat := by infer_instance] : Nat := 1", ProofLangCase.ACCEPTED);
        yield return Module("a sorry for a definition's value", "def f : Nat := by sorry", ProofLangCase.ACCEPTED);
        yield return Module("a sorry in a list", "def f : List Nat := [by sorry, 1]", ProofLangCase.ACCEPTED);
        yield return Module("a tactic block at the end with nothing in it", "def f : Nat := by", COMMAND, 1, "by");
        yield return Module("a proof of termination by tactics", "def f : Nat \u2192 Nat\n  | n => n\ndecreasing_by simp", COMMAND, 3, "decreasing_by");
        yield return Module("a tactic block in a variable's default", "variable (n : Nat := by exact 1)", COMMAND, 1, "exact");
        yield return Module("a tactic block in a notation's right-hand side", "notation \"x\" => (by simp : True)", COMMAND, 1, "simp");
    }

    private static IEnumerable<ProofLangCase> Options()
    {
        yield return Module("a linter switched on", "set_option linter.style.header true", OPTION, 1, "linter.style.header");
        yield return Module("every linter", "set_option linter.all false", OPTION, 1, "linter.all");
        yield return Module("a linter switched off, and one every text may set switched on", "set_option linter.style.header false\nset_option linter.unusedVariables true", ProofLangCase.ACCEPTED);
        yield return Module("the profiler's server", "set_option trace.profiler.serve true", OPTION, 1, "trace.profiler.serve");
        yield return Module("the profiler's file", "set_option trace.profiler.output \"p.json\"", OPTION, 1, "trace.profiler.output");
        yield return Module("documentation read as code", "set_option doc.verso true", OPTION, 1, "doc.verso");
        yield return Module("elaboration off the main thread", "set_option Elab.async false", OPTION, 1, "Elab.async");
        yield return Module("an option of the compiler", "set_option compiler.extract_closed false", OPTION, 1, "compiler.extract_closed");
        yield return Module("the most heartbeats", "set_option maxHeartbeats 10000000 in\ndef f := 1", ProofLangCase.ACCEPTED);
        yield return Module("a budget of nine digits", "set_option maxHeartbeats 100000000 in\ndef f := 1", OPTION, 1, "maxHeartbeats");
        yield return Module("a budget set to a flag", "set_option maxHeartbeats true in\ndef f := 1", OPTION, 1, "maxHeartbeats");
        yield return Module("the deepest recursion", "set_option maxRecDepth 10000 in\ndef f := 1", ProofLangCase.ACCEPTED);
        yield return Module("a recursion past its ceiling", "set_option maxRecDepth 10001 in\ndef f := 1", OPTION, 1, "maxRecDepth");
        yield return Module("the deepest pending instances", "set_option maxSynthPendingDepth 10 in\ndef f := 1", ProofLangCase.ACCEPTED);
        yield return Module("pending instances past their ceiling", "set_option maxSynthPendingDepth 11 in\ndef f := 1", OPTION, 1, "maxSynthPendingDepth");
        yield return Module("auto-bound implicits switched on", "set_option autoImplicit true", ProofLangCase.ACCEPTED);
    }

    private static IEnumerable<ProofLangCase> Shapes()
    {
        yield return Module("a scoped instance", "scoped instance : Inhabited Nat := \u27e80\u27e9", ProofLangCase.ACCEPTED);
        yield return Module("a definition that does not recur", "nonrec def f : Nat := 1", COMMAND, 1, "nonrec");
        yield return Module("an attribute local and scoped at once", "@[local scoped simp] def f : Nat := 1", ATTRIBUTE, 1, "scoped");
        yield return Module("a private section", "private section\nend", COMMAND, 1, "private");
        yield return Module("a protected section", "protected section\nend", COMMAND, 1, "protected");
        yield return Module("a private structure, a protected class, a noncomputable instance",
            "private structure P where\n  x : Nat\nprotected class C (\u03b1 : Type) where\n  y : \u03b1\nnoncomputable instance : Inhabited Nat := \u27e80\u27e9", ProofLangCase.ACCEPTED);
        yield return Module("an option whose name ends in a dot", "set_option linter. false", OPTION, 1, "linter");
        yield return Module("Carleson's measure argument", "structure B (f : Nat \u2192 Nat) (\u03bc : Nat := by volume_tac) : Prop where\n  h : f \u03bc = \u03bc\n" + THEOREM, ProofLangCase.ACCEPTED);
    }

    private static ProofLangCase Module(string idea, string text, string expect, int line = 0, string construct = "")
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Module, text, expect, line, construct);
    }

    #endregion
}
