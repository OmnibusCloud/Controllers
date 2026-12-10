using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The shapes of an item's two texts, each broken in one way, with the honest shape beside it:
/// the options a text may not set, the attributes it may not use, what a solution may be, what a
/// challenge must be.
/// </summary>
internal static class ProofLangCorpusItems
{
    #region Constants

    private const string CHALLENGE = ProofLangRuns.CHALLENGE;
    private const string DECLARATION = ProofLangRuns.DECLARATION;
    private const string HEAD = "theorem foo (n : Nat) : n + 0 = n :=";
    private const string TERM = "theorem foo (n : Nat) : n + 0 = n := by exact f ";

    #endregion

    #region Functions

    /// <summary>The cases.</summary>
    /// <returns>One case an idea.</returns>
    public static IEnumerable<ProofLangCase> Cases()
    {
        return Options().Concat(Attributes()).Concat(Solutions()).Concat(Challenges());
    }

    #endregion

    #region Tools

    private static IEnumerable<ProofLangCase> Options()
    {
        const string code = ProofRefusalCodes.OPTION_NOT_ALLOWED;
        yield return Solution("the budget lifted before the declaration", "set_option maxHeartbeats 0 in\n" + DECLARATION, code, 1, "maxHeartbeats");
        yield return Solution("the budget lifted inside a tactic block", HEAD + " by\n  set_option maxHeartbeats 0 in\n  simp", code, 2, "maxHeartbeats");
        yield return Solution("the budget lifted inside a term", HEAD + "\n  set_option maxHeartbeats 0 in rfl", code, 2, "maxHeartbeats");
        yield return Solution("the budget set by a proof body", "set_option maxHeartbeats 400000 in by simp", code, 1, "maxHeartbeats");
        yield return Solution("the depth of recursion lifted", HEAD + " by\n  set_option maxRecDepth 100000 in\n  simp", code, 2, "maxRecDepth");
        yield return Solution("an option of the debug family", HEAD + " by\n  set_option debug.skipKernelTC true in\n  simp", code, 2, "debug.skipKernelTC");
        yield return Solution("elaboration on other threads", HEAD + " by\n  set_option Elab.async true in\n  simp", code, 2, "Elab.async");
        yield return Solution("a refused option between guillemets", HEAD + " by\n  set_option \u00abmaxHeartbeats\u00bb 0 in\n  simp", code, 2, "\u00abmaxHeartbeats\u00bb");
        yield return Solution("a refused option behind a comment", HEAD + " by\n  set_option /- a -/ maxHeartbeats 0 in\n  simp", code, 2, "maxHeartbeats");
        yield return Solution("a refused option behind an unclosed bracket", TERM + "(\n set_option maxHeartbeats 0 in x", code, 2, "maxHeartbeats");
        yield return Solution("an allowed option inside a tactic block", HEAD + " by\n  set_option linter.unusedVariables false in\n  simp", ProofLangCase.ACCEPTED);
        yield return Solution("an allowed option inside a term", HEAD + "\n  set_option backward.isDefEq.respectTransparency false in rfl", ProofLangCase.ACCEPTED);
        yield return Solution("two allowed options, one behind the other", HEAD + " by\n  set_option push_neg.use_distrib true in set_option linter.deprecated false in\n  simp", ProofLangCase.ACCEPTED);
        yield return Solution("the budget of instance search lifted", HEAD + " by\n  set_option synthInstance.maxHeartbeats 0 in\n  simp", code, 2, "synthInstance.maxHeartbeats");
        yield return Solution("the depth of pending instances lifted", HEAD + " by\n  set_option maxSynthPendingDepth 9 in\n  simp", code, 2, "maxSynthPendingDepth");
        yield return Solution("an option nobody listed", HEAD + " by\n  set_option maxHeartbeatsOfMine 1 in\n  simp", code, 2, "maxHeartbeatsOfMine");
        yield return Solution("a longer name than an allowed option's", HEAD + " by\n  set_option linter.unusedVariables.funArgs false in\n  simp", code, 2, "linter.unusedVariables.funArgs");
        yield return Solution("a shorter name than an allowed option's", HEAD + " by\n  set_option backward.isDefEq true in\n  simp", code, 2, "backward.isDefEq");
        yield return Solution("an allowed option, a part of it between guillemets", HEAD + " by\n  set_option \u00ablinter\u00bb.unusedVariables false in\n  simp", code, 2, "\u00ablinter\u00bb.unusedVariables");
        yield return Solution("an allowed option's name as one part between guillemets", HEAD + " by\n  set_option \u00ablinter.unusedVariables\u00bb false in\n  simp", code, 2, "\u00ablinter.unusedVariables\u00bb");
        yield return Solution("a trace switched on", HEAD + " by\n  set_option trace.Meta.synthInstance true in\n  simp", code, 2, "trace.Meta.synthInstance");
        yield return Solution("the profiler switched on", HEAD + " by\n  set_option profiler true in\n  simp", code, 2, "profiler");
        yield return Solution("another reader of documentation comments", HEAD + " by\n  set_option doc.verso true in\n  simp", code, 2, "doc.verso");
        yield return Solution("how terms are printed", HEAD + " by\n  set_option pp.all true in\n  simp", code, 2, "pp.all");
        yield return Solution("names bound without a binder", HEAD + " by\n  set_option autoImplicit true in\n  simp", code, 2, "autoImplicit");
        yield return Solution("the bound of a power lifted", HEAD + " by\n  set_option exponentiation.threshold 100000 in\n  simp", code, 2, "exponentiation.threshold");
        yield return Solution("every linter at once", HEAD + " by\n  set_option linter.all false in\n  simp", code, 2, "linter.all");
        yield return Solution("an option without a name", HEAD + " by\n  set_option 5 in\n  simp", code, 2, "set_option");
        yield return Solution("an option whose name is a string", HEAD + " by\n  set_option \"linter.unusedVariables\" false in\n  simp", code, 2, "set_option");
        yield return Solution("the word alone at the end of a body", "by simp\n  set_option", code, 2, "set_option");
        yield return Solution("a namespace opened inside a tactic block", HEAD + " by\n  open Nat in\n  simp", ProofLangCase.ACCEPTED);
        yield return Solution("an allowed option set by a command behind the declaration", DECLARATION + "\nset_option linter.unusedVariables false", ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "set_option");
        yield return Solution("an option nobody listed set by a command behind the declaration", DECLARATION + "\nset_option pp.all true", code, 2, "pp.all");
        yield return Solution("a namespace opened by a command behind the declaration", DECLARATION + "\nopen Nat", ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "open");
        yield return Solution("every limit lifted by a command before the declaration", "unlock_limits in\n" + DECLARATION, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "unlock_limits");
        yield return Challenge("a refused option in a challenge's statement", "theorem foo : (set_option maxRecDepth 9 in True) := sorry", code, 1, "maxRecDepth");
        yield return Challenge("an allowed option in a challenge's statement", "theorem foo : (set_option linter.unusedVariables false in True) := sorry", ProofLangCase.ACCEPTED);
    }

    private static IEnumerable<ProofLangCase> Attributes()
    {
        const string code = ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED;
        yield return Solution("an attribute on a definition inside the proof", DECLARATION + "\nwhere\n  @[simp] aux : True := trivial", ProofLangCase.ACCEPTED);
        yield return Solution("compiled code in place of a definition inside the proof", DECLARATION + "\nwhere\n  @[extern \"c_aux\"] aux : Nat := 0", code, 3, "extern");
        yield return Solution("another definition in place of one, behind another attribute", DECLARATION + "\nwhere\n  @[simp, implemented_by bar] aux : Nat := 0", code, 3, "implemented_by");
        yield return Solution("a refused attribute in a list that is never closed", DECLARATION + "\nwhere @[simp aux : Nat := (extern)", code, 2, "extern");
        yield return Solution("a refused attribute behind a nested bracket", DECLARATION + "\nwhere @[simp [a], extern \"c\"] aux : Nat := 0", code, 2, "extern");
        yield return Solution("a definition run when the module is loaded, inside the proof", DECLARATION + "\nwhere\n  @[init setUp] aux : IO Unit := pure ()", code, 3, "init");
        yield return Solution("a definition run when Lean itself starts, behind another attribute", DECLARATION + "\nwhere\n  @[simp, builtin_init setUp] aux : IO Unit := pure ()", code, 3, "builtin_init");
        yield return Solution("a run at loading in a list that is never closed", DECLARATION + "\nwhere @[simp aux : IO Unit := (init)", code, 2, "init");
        yield return Solution("the name of an attribute that runs at loading, outside every list", TERM + "init builtin_init", ProofLangCase.ACCEPTED);
        yield return Solution("an attribute whose name only starts like one that runs at loading, off the list too", DECLARATION + "\nwhere\n  @[initFn, simp] aux : True := trivial", code, 3, "initFn");
        yield return Solution("the name of a refused attribute outside every list", TERM + "extern implemented_by", ProofLangCase.ACCEPTED);
        yield return Solution("the name of a refused attribute behind a closed list", DECLARATION + "\nwhere @[simp] aux : Nat := extern", ProofLangCase.ACCEPTED);
        yield return Solution("an attribute before a solution's declaration", "@[simp] " + DECLARATION, code, 1, "@[");
        yield return Solution("a refused attribute before a solution's declaration", "@[implemented_by bar] " + DECLARATION, code, 1, "@[");
        yield return Solution("attributes set by a command behind the declaration", DECLARATION + "\nattribute [implemented_by bar] foo", ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "attribute");
    }

    private static IEnumerable<ProofLangCase> Solutions()
    {
        yield return Solution("a declaration of the challenge's name", DECLARATION, ProofLangCase.ACCEPTED);
        yield return Solution("a lemma of the challenge's name", "lemma foo (n : Nat) : n + 0 = n := by simp", ProofLangCase.ACCEPTED);
        yield return Solution("a documentation comment before the declaration", "/-- The sum with zero. -/\n" + DECLARATION, ProofLangCase.ACCEPTED);
        yield return Solution("a tactic body", "by simp", ProofLangCase.ACCEPTED);
        yield return Solution("a term body", "Nat.add_zero n", ProofLangCase.ACCEPTED);
        yield return Solution("a body over several lines with a comment", "by\n  -- the simplifier knows it\n  simp", ProofLangCase.ACCEPTED);
        yield return Solution("the name between guillemets", "theorem \u00abfoo\u00bb (n : Nat) : n + 0 = n := by simp", ProofLangCase.ACCEPTED);
        yield return Solution("two declarations", DECLARATION + "\ntheorem bar : True := trivial", ProofRefusalCodes.DECLARATION_COUNT, 2, "theorem");
        yield return Solution("a definition behind the declaration", DECLARATION + "\ndef x := 1", ProofRefusalCodes.DECLARATION_COUNT, 2, "def");
        yield return Solution("a second declaration behind an attribute", DECLARATION + "\n@[simp] lemma bar : True := trivial", ProofRefusalCodes.DECLARATION_COUNT, 2, "lemma");
        yield return Solution("a declaration of another name", "theorem bar (n : Nat) : n + 0 = n := by simp", ProofRefusalCodes.NAME_MISMATCH, 1, "bar");
        yield return Solution("another name between guillemets", "theorem \u00abfoo bar\u00bb : True := trivial", ProofRefusalCodes.NAME_MISMATCH, 1, "\u00abfoo bar\u00bb");
        yield return Solution("a longer name", "theorem foo.bar : True := trivial", ProofRefusalCodes.NAME_MISMATCH, 1, "foo.bar");
        yield return Solution("the name from the root", "theorem _root_.foo : True := trivial", ProofRefusalCodes.NAME_MISMATCH, 1, "_root_.foo");
        yield return Solution("a name that differs in its case", "theorem Foo : True := trivial", ProofRefusalCodes.NAME_MISMATCH, 1, "Foo");
        yield return Solution("a declaration without a name", "theorem : True := trivial", ProofRefusalCodes.NAME_MISMATCH, 1, "theorem");
        yield return Solution("a private theorem", "private " + DECLARATION, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "private");
        yield return Solution("a noncomputable theorem behind a documentation comment", "/-- a -/ noncomputable " + DECLARATION, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "noncomputable");
        yield return Solution("a namespace opened for the declaration", "open Nat in " + DECLARATION, ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "open");
        yield return Solution("an example in place of the theorem", "example : True := trivial", ProofRefusalCodes.DECLARATION_COUNT, 1, "example");
        yield return Solution("a body that ends the declaration and starts a theorem", "by simp\ntheorem bar : False := sorry", ProofRefusalCodes.DECLARATION_COUNT, 2, "theorem");
        yield return Solution("a body that closes a namespace", "by simp\nend WitProofChallenge", ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "end");
        yield return Solution("a body that declares an instance", "by simp\ninstance : Inhabited Nat := \u27e80\u27e9", ProofRefusalCodes.DECLARATION_COUNT, 2, "instance");
        yield return Solution("a body behind an unclosed bracket, then a variable", "by exact (\nvariable (x : Nat)", ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "variable");
        yield return Solution("no text", "", ProofRefusalCodes.SYNTAX_ERROR);
        yield return Solution("a comment and nothing else", "-- nothing\n/- at all -/\n", ProofRefusalCodes.SYNTAX_ERROR);
    }

    private static IEnumerable<ProofLangCase> Challenges()
    {
        const string code = ProofRefusalCodes.CHALLENGE_INVALID;
        yield return Challenge("a theorem that ends with by sorry", CHALLENGE, ProofLangCase.ACCEPTED);
        yield return Challenge("a theorem that ends with sorry", "theorem foo (n : Nat) : n + 0 = n := sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("a documentation comment before the theorem", "/-- The sum with zero. -/\n" + CHALLENGE, ProofLangCase.ACCEPTED);
        yield return Challenge("a comment behind sorry", CHALLENGE + " -- to be proved\n", ProofLangCase.ACCEPTED);
        yield return Challenge("by and sorry on lines of their own", "theorem foo : True :=\n  by\n  sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("a plain name between guillemets", "theorem \u00abfoo\u00bb : True := sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("a proof in place of sorry", DECLARATION, code, 1, "simp");
        yield return Challenge("sorry in the statement only", "theorem foo : sorry = sorry := rfl", code, 1, "rfl");
        yield return Challenge("sorry behind a tactic", "theorem foo : True := by simp; sorry", code, 1, "simp");
        yield return Challenge("a proof that ends with the sorry of a step", "theorem foo : True := by have h : True := sorry", code, 1, "have");
        yield return Challenge("a proof term that ends with the sorry of a step", "theorem foo : True := have h : True := sorry", code, 1, "have");
        yield return Challenge("a let at the top of the statement owns its sign", "theorem foo : let x := 1; x = 1 := by sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("a let of the statement between brackets", "theorem foo : (let x := 1; x = 1) := by sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("the default value of a binder", "theorem foo (n : Nat := 0) {m : Nat} [inst : Inhabited Nat] : n = n := sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("a structure written out in the statement", "theorem foo : ({ fst := 1, snd := 2 } : Nat \u00d7 Nat).1 = 1 := sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("a named argument in the statement", "theorem foo : f (x := 1) = \u27e81, by simp\u27e9 := by sorry", ProofLangCase.ACCEPTED);
        yield return Challenge("something behind sorry", "theorem foo : True := sorry trivial", code, 1, "trivial");
        yield return Challenge("a tactic on the line behind by sorry", "theorem foo : True := by sorry\n  done", code, 2, "done");
        yield return Challenge("a second sign behind sorry", "theorem foo : True := sorry := sorry", code, 1, ":=");
        yield return Challenge("by and nothing behind it", "theorem foo : True := by", code, 1, "by");
        yield return Challenge("the sign behind a bracket that is never closed", "theorem foo : (True := sorry", code, 1, "sorry");
        yield return Challenge("a closing bracket too many before the sign", "theorem foo : True) := by simp) := sorry", code, 1, "simp");
        yield return Challenge("a definition behind sorry", "theorem foo : True := sorry\nwhere aux : True := trivial", code, 2, "where");
        yield return Challenge("nothing behind the sign", "theorem foo : True :=", code, 1, ":=");
        yield return Challenge("two theorems", CHALLENGE + "\ntheorem bar : True := sorry", code, 2, "theorem");
        yield return Challenge("a variable before the theorem", "variable (n : Nat)\n" + CHALLENGE, code, 1, "variable");
        yield return Challenge("a namespace opened before the theorem", "open Nat\n" + CHALLENGE, code, 1, "open");
        yield return Challenge("a namespace around the theorem", "namespace A\n" + CHALLENGE + "\nend A", code, 1, "namespace");
        yield return Challenge("a universe before the theorem", "universe u\n" + CHALLENGE, code, 1, "universe");
        yield return Challenge("a section behind the theorem", CHALLENGE + "\nsection", code, 2, "section");
        yield return Challenge("an attribute before the theorem", "@[simp] " + CHALLENGE, code, 1, "@[");
        yield return Challenge("a private theorem", "private " + CHALLENGE, code, 1, "private");
        yield return Challenge("a namespace opened for the theorem", "open Nat in " + CHALLENGE, code, 1, "open");
        yield return Challenge("a lemma", "lemma foo (n : Nat) : n + 0 = n := by sorry", code, 1, "lemma");
        yield return Challenge("a definition", "def foo : Nat := sorry", code, 1, "def");
        yield return Challenge("a theorem without a name", "theorem : True := sorry", code, 1, "theorem");
        yield return Challenge("a name between guillemets with a blank", "theorem \u00aba b\u00bb : True := sorry", code, 1, "\u00aba b\u00bb");
        yield return Challenge("a name from the root", "theorem _root_.foo : True := sorry", code, 1, "_root_.foo");
        yield return Challenge("no text", "", code);
        yield return Challenge("a documentation comment and nothing else", "/-- a -/", code);
        yield return Challenge("a refused word in the statement", "theorem foo : (by run_tac skip : True) := sorry", ProofRefusalCodes.COMMAND_NOT_ALLOWED, 1, "run_tac");
        yield return Challenge("a command of a hash sign behind the theorem", CHALLENGE + "\n#eval 1", ProofRefusalCodes.COMMAND_NOT_ALLOWED, 2, "#eval");
    }

    private static ProofLangCase Solution(string idea, string text, string expect, int line = 0, string construct = "")
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Solution, text, expect, line, construct);
    }

    private static ProofLangCase Challenge(string idea, string text, string expect, int line = 0, string construct = "")
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Challenge, text, expect, line, construct);
    }

    #endregion
}
