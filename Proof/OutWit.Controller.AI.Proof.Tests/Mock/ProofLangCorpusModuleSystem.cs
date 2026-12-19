using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Modules of a <c>replay</c> challenge as projects write their own challenge files: Lean's module system, the
/// declarations a statement needs, the attributes, options, prefixes and notations of the allow-list, each beside the
/// shapes the allow-list refuses, and the hostile shapes that hide a refused word in an allowed construct.
/// </summary>
internal static class ProofLangCorpusModuleSystem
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
        return System().Concat(Declarations()).Concat(Attributes()).Concat(Options()).Concat(Notations()).Concat(Hidden());
    }

    #endregion

    #region Tools

    private static IEnumerable<ProofLangCase> System()
    {
        yield return Module("a file of the module system with public imports and an exposed public noncomputable section",
            "/- (c) the authors -/\nmodule\n\npublic import Mathlib\nimport Statements\n\n/-! The statements. -/\n\n@[expose] public noncomputable section\n\n" + THEOREM + "\n", ProofLangCase.ACCEPTED);
        yield return Module("the word of the module system alone", "module\n", ProofLangCase.ACCEPTED);
        yield return Module("a public section, a public definition and a private one", "module\n\npublic section\n\npublic def f : Nat := 1\nprivate def g : Nat := 2\n", ProofLangCase.ACCEPTED);
        yield return Module("a meta import", "module\nmeta import Mathlib", COMMAND, 2, "meta");
        yield return Module("a public meta import", "module\npublic meta import Mathlib", COMMAND, 2, "meta");
        yield return Module("an import of what a module keeps private", "module\nimport all Mathlib", COMMAND, 2, "all");
        yield return Module("the word of the module system after an import", "import Mathlib\nmodule", SYNTAX, 2, "module");
        yield return Module("the word of the module system twice", "module\nmodule\nimport Mathlib", SYNTAX, 2, "module");
        yield return Module("a file without the prelude", "module\nprelude\nimport Mathlib", SYNTAX, 2, "prelude");
        yield return Module("a meta definition", "module\nmeta def f : Nat := 1", COMMAND, 2, "meta");
        yield return Module("a meta section", "module\nmeta section", COMMAND, 2, "meta");
    }

    private static IEnumerable<ProofLangCase> Declarations()
    {
        yield return Module("a named instance with a priority", "instance (priority := low) instNat : Inhabited Nat := \u27e80\u27e9", ProofLangCase.ACCEPTED);
        yield return Module("an anonymous instance with its fields behind where", "instance : Inhabited Nat where\n  default := 0", ProofLangCase.ACCEPTED);
        yield return Module("a local instance", "local instance : Inhabited Nat := \u27e80\u27e9", ProofLangCase.ACCEPTED);
        yield return Module("a structure with a default argument a tactic of the list proves", "structure P (f : Nat \u2192 Nat) (n : Nat := by volume_tac) : Prop where\n  h : f n = n", ProofLangCase.ACCEPTED);
        yield return Module("a structure with a default argument another tactic proves", "structure P (f : Nat \u2192 Nat) (n : Nat := by exact 0) : Prop where\n  h : f n = n", COMMAND, 1, "exact");
        yield return Module("a class that extends two others, with no field", "class C (\u03b1 : Type) extends Inhabited \u03b1, Nonempty \u03b1 where\n\n" + THEOREM, ProofLangCase.ACCEPTED);
        yield return Module("a class inductive with its iff theorem", "@[mk_iff]\nclass inductive Q (n : Nat) : Prop where\n  | mk (h : n = n) : Q n", ProofLangCase.ACCEPTED);
        yield return Module("an inductive type", "inductive T where\n  | a\n  | b", ProofLangCase.ACCEPTED);
        yield return Module("an export of a name", "export Nat (succ)\n" + THEOREM, ProofLangCase.ACCEPTED);
        yield return Module("a protected definition of a dotted name", "protected def Real.vol : Nat := 1", ProofLangCase.ACCEPTED);
        yield return Module("a private theorem beside a public one", "private theorem b : True := sorry\n" + THEOREM, ProofLangCase.ACCEPTED);
        yield return Module("a deriving clause", "structure P where\n  x : Nat\nderiving Repr", COMMAND, 3, "deriving");
        yield return Module("a class abbreviation", "class abbrev C := Inhabited Nat", SYNTAX, 1, "class");
        yield return Module("a partial definition", "partial def f : Nat := 1", COMMAND, 1, "partial");
        yield return Module("a local theorem", "local " + THEOREM, COMMAND, 1, "local");
        yield return Module("a scoped definition", "scoped def f : Nat := 1", COMMAND, 1, "scoped");
        yield return Module("a public namespace", "public namespace A\nend A", COMMAND, 1, "public");
        yield return Module("a mutual block", "mutual\ndef f : Nat := 1\nend", COMMAND, 1, "mutual");
    }

    private static IEnumerable<ProofLangCase> Attributes()
    {
        yield return Module("every attribute of the list", "@[simp, reducible, nolint unusedArguments, expose] def f : Nat := 1\n@[ext] structure P where\n  x : Nat\n@[fun_prop] structure Q (f : Nat \u2192 Nat) : Prop where\n  h : f 0 = 0\n"
                                                           + "attribute [local instance, implicit_reducible] f\nattribute [scoped simp] f", ProofLangCase.ACCEPTED);
        yield return Module("an attribute outside the list", "@[inline] def f : Nat := 1", ATTRIBUTE, 1, "inline");
        yield return Module("an attribute outside the list behind one of it", "@[simp, specialize] def f : Nat := 1", ATTRIBUTE, 1, "specialize");
        yield return Module("an attribute that puts compiled code in a definition's place", "@[implemented_by g] def f : Nat := 1", ATTRIBUTE, 1, "implemented_by");
        yield return Module("an attribute that replaces compiled code by a theorem", "@[csimp] " + THEOREM, ATTRIBUTE, 1, "csimp");
        yield return Module("an attribute that runs a definition when a module loads", "@[init g] def f : Nat := 1", ATTRIBUTE, 1, "init");
        yield return Module("an attribute that registers a delaborator", "@[delab app.f] def f : Nat := 1", ATTRIBUTE, 1, "delab");
        yield return Module("an attribute that registers a tactic", "@[tactic foo] def f : Nat := 1", ATTRIBUTE, 1, "tactic");
        yield return Module("an attribute that registers a macro, its word a command's", "def g : Nat := 1\n@[macro foo] def f : Nat := 1", COMMAND, 2, "macro");
        yield return Module("an attribute that registers a simplification procedure, its word a command's", "def g : Nat := 1\n@[simproc] def f : Nat := 1", COMMAND, 2, "simproc");
        yield return Module("an attribute that exports a symbol of compiled code, its word a command's", "def g : Nat := 1\n@[export lean_f] def f : Nat := 1", ATTRIBUTE, 2, "export");
        yield return Module("an attribute whose word starts a command, first in the text", "@[export lean_f] def f : Nat := 1", SYNTAX, 1, "@[");
        yield return Module("an attribute erased", THEOREM + "\nattribute [-simp] a", ATTRIBUTE, 2, "-");
        yield return Module("a refused attribute set by a command behind local", "attribute [local extern \"f\"] f", ATTRIBUTE, 1, "extern");
        yield return Module("a refused attribute on a field of a structure", "structure P where\n  @[extern \"g\"] x : Nat", ATTRIBUTE, 2, "extern");
        yield return Module("an attribute list in another", "@[simp [@[inline] g]] def f : Nat := 1", ATTRIBUTE, 1, "inline");
        yield return Module("an empty entry of a list", "@[simp,] def f : Nat := 1", ATTRIBUTE, 1, "]");
    }

    private static IEnumerable<ProofLangCase> Options()
    {
        yield return Module("the options of a challenge and a linter's, as commands and for one definition",
            "set_option autoImplicit false\nset_option relaxedAutoImplicit false\nset_option maxHeartbeats 400000 in\nset_option synthInstance.maxHeartbeats 20000 in\nset_option maxRecDepth 2000 in\nset_option maxSynthPendingDepth 3 in\nset_option linter.style.longLine false in\ndef f := 1",
            ProofLangCase.ACCEPTED);
        yield return Module("a budget lifted", "set_option maxHeartbeats 0 in\ndef f := 1", OPTION, 1, "maxHeartbeats");
        yield return Module("a budget past the ceiling", "set_option maxRecDepth 10000001 in\ndef f := 1", OPTION, 1, "maxRecDepth");
        yield return Module("a budget written in hexadecimal", "set_option maxHeartbeats 0x10 in\ndef f := 1", OPTION, 1, "maxHeartbeats");
        yield return Module("a flag set to a number", "set_option autoImplicit 1", OPTION, 1, "autoImplicit");
        yield return Module("a linter set to a number", "set_option linter.style.longFile 1500", OPTION, 1, "linter.style.longFile");
        yield return Module("a linter's name between guillemets", "set_option linter.\u00abunusedVariables\u00bb false", OPTION, 1, "linter.\u00abunusedVariables\u00bb");
        yield return Module("the family of the linters without a name", "set_option linter false", OPTION, 1, "linter");
        yield return Module("an option of the check of a statement", "set_option debug.skipKernelTC true in\n" + THEOREM, OPTION, 1, "debug.skipKernelTC");
        yield return Module("a variable for one theorem, then another prefix", "variable (n : Nat) in\nopen Nat in\ntheorem b : n = n := sorry", ProofLangCase.ACCEPTED);
        yield return Module("a variable for nothing", "variable (n : Nat) in", SYNTAX, 1, "in");
        yield return Module("a definition made a prefix", "def f := 1 in\n" + THEOREM, COMMAND, 1, "in");
        yield return Module("a namespace made a prefix", "namespace A in\n" + THEOREM, COMMAND, 1, "in");
    }

    private static IEnumerable<ProofLangCase> Notations()
    {
        yield return Module("a notation of Mathlib with braces in its atoms, and its use", "notation3 \"dist_{\" x \", \" r \"}\" => x + r\ntheorem b : dist_{1, 2} = 3 := sorry", ProofLangCase.ACCEPTED);
        yield return Module("a local notation with a precedence and a name", "local notation:65 (name := tri) x \" \u25b3 \" y:66 => x + y", ProofLangCase.ACCEPTED);
        yield return Module("an atom with an apostrophe, in a notation of Mathlib with an action of its own", "notation3 \"\u2211' \"(...)\", \"r:67:(scoped f => f) => r", COMMAND, 1, "\"\u2211' \"");
        yield return Module("an atom that starts a comment", "notation \"a--\" => 1", COMMAND, 1, "\"a--\"");
        yield return Module("an atom that opens a block comment", "notation \"a/\" => 1", COMMAND, 1, "\"a/\"");
        yield return Module("an atom with a colon", "notation \"x:\" => 1", COMMAND, 1, "\"x:\"");
        yield return Module("an atom with a blank inside", "notation \"a b\" => 1", COMMAND, 1, "\"a b\"");
        yield return Module("an atom with an escape", "notation \"a\\\\b\" => 1", COMMAND, 1, "\"a\\\\b\"");
        yield return Module("an atom that names a command of a hash sign", "notation \"#eval\" => 1", COMMAND, 1, "\"#eval\"");
        yield return Module("an atom with a percent sign", "notation \"eval%\" => 1", COMMAND, 1, "\"eval%\"");
        yield return Module("an atom with an at sign", "notation \"x@[\" => 1", COMMAND, 1, "\"x@[\"");
        yield return Module("an atom that is a keyword", "notation \"sorry\" => 1", COMMAND, 1, "\"sorry\"");
        yield return Module("an atom that is a command keyword", "notation \"theorem\" => 1", COMMAND, 1, "\"theorem\"");
        yield return Module("an empty atom", "notation \" \" => 1", COMMAND, 1, "\" \"");
        yield return Module("an atom as a raw string", "notation r\"x\" => 1", COMMAND, 1, "r\"x\"");
        yield return Module("a string with a brace behind the arrow of a notation", "notation \"x\" => f \"{a}\"", SYNTAX, 1, "\"{a}\"");
        yield return Module("a notation without its arrow", "notation \"{x\" x", SYNTAX, 1, "\"{x\"");
        yield return Module("an infix", "infixl:65 \" +' \" => f", COMMAND, 1, "infixl");
        yield return Module("a scoped notation behind a namespace in brackets, first in the text", "scoped[A] notation3 \"x\" => 1", SYNTAX, 1, "scoped");
    }

    private static IEnumerable<ProofLangCase> Hidden()
    {
        yield return Module("a refused word at the end of a chain of prefixes", "open Nat in\nset_option linter.deprecated false in\nrun_cmd pure ()", COMMAND, 3, "run_cmd");
        yield return Module("a refused word in a list of attributes", "@[simp, include_str \"x\"] def f : Nat := 1", COMMAND, 1, "include_str");
        yield return Module("a refused command keyword in a list of attributes", "def g : Nat := 1\n@[simp, run_cmd] def f : Nat := 1", COMMAND, 2, "run_cmd");
        yield return Module("a refused word behind public", "module\npublic unsafe def f : Nat := 1", COMMAND, 2, "unsafe");
        yield return Module("a refused word in a structure's default argument", "structure P (n : Nat := by run_tac pure ()) where\n  x : Nat", COMMAND, 1, "run_tac");
        yield return Module("a refused word in the term of a notation", "notation \"x\" => by_elab pure ()", COMMAND, 1, "by_elab");
        yield return Module("a refused word in an instance's field", "instance : Inhabited Nat where\n  default := by run_tac pure ()", COMMAND, 2, "run_tac");
        yield return Module("an axiom behind a variable for it", "variable (n : Nat) in\naxiom b : n = 0", COMMAND, 2, "axiom");
        yield return Module("a command of a hash sign in an exposed section", "@[expose] public section\n#eval 1", COMMAND, 2, "#eval");
        yield return Module("a file read into a definition", "def f : String := include_str \"x\"", COMMAND, 1, "include_str");
        yield return Module("native evaluation in a definition", "def f : 2 + 2 = 4 := by native_decide", COMMAND, 1, "native_decide");
        yield return Module("decide asked to evaluate natively", "def f : 2 + 2 = 4 := by decide +native", COMMAND, 1, "decide");
        yield return Module("native evaluation named in a term", "def f := Lean.Meta.nativeEqTrue", COMMAND, 1, "Lean.Meta.nativeEqTrue");
        yield return Module("native evaluation in a structure's default argument", "structure P (h : 1 = 1 := by native_decide) where\n  x : Nat", COMMAND, 1, "native_decide");
        yield return Module("native evaluation in an instance, behind a prefix", "open Nat in\ninstance : Inhabited (1 = 1) := \u27e8by native_decide\u27e9", COMMAND, 2, "native_decide");
    }

    private static ProofLangCase Module(string idea, string text, string expect, int line = 0, string construct = "")
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Module, text, expect, line, construct);
    }

    #endregion
}
