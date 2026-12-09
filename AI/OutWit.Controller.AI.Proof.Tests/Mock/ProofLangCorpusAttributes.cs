using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// The attributes of a proof's own declarations (<c>where</c>, <c>let rec</c>), held to the list every text may use: an
/// attribute off it can register code of the text that Lean runs later in the same text (an elaborator of the command
/// that stands behind a solution, a delaborator, an unexpander, a macro, an extension of a tactic), each refused beside
/// the attributes of the list, with <c>local</c> or <c>scoped</c> once before one or not.
/// </summary>
internal static class ProofLangCorpusAttributes
{
    #region Constants

    private const string ATTRIBUTE = ProofRefusalCodes.ATTRIBUTE_NOT_ALLOWED;
    private const string DECLARATION = ProofLangRuns.DECLARATION;

    #endregion

    #region Functions

    /// <summary>The cases.</summary>
    /// <returns>One case an idea.</returns>
    public static IEnumerable<ProofLangCase> Cases()
    {
        return Registering().Concat(Listed());
    }

    #endregion

    #region Tools

    private static IEnumerable<ProofLangCase> Registering()
    {
        yield return Where("an elaborator of a command, for the command behind the solution", "@[command_elab WitProof.report] hook : Lean.Elab.Command.CommandElab := fun _ => pure ()", "command_elab");
        yield return Where("an elaborator of a term", "@[term_elab Lean.Parser.Term.app] hook : Lean.Elab.Term.TermElab := fun _ _ => default", "term_elab");
        yield return Where("an elaborator of a tactic", "@[tactic Lean.Parser.Tactic.simp] hook : Lean.Elab.Tactic.Tactic := fun _ => pure ()", "tactic");
        yield return Where("a delaborator", "@[delab app.Nat.succ] hook : Lean.PrettyPrinter.Delaborator.Delab := default", "delab");
        yield return Where("an unexpander", "@[app_unexpander Nat.succ] hook : Lean.PrettyPrinter.Unexpander := fun _ => throw ()", "app_unexpander");
        yield return Where("an extension of positivity", "@[positivity _ + _] hook : Mathlib.Meta.Positivity.PositivityExt := default", "positivity");
        yield return Where("an extension of norm_num, behind an attribute of the list", "@[simp, norm_num _ + _] hook : Mathlib.Meta.NormNum.NormNumExt := default", "norm_num");
        yield return Where("compiled code replaced by a theorem", "@[csimp] hook : @f = @g := rfl", "csimp");
        yield return Where("a rule of aesop", "@[aesop safe apply] hook : True := trivial", "aesop");
        yield return Where("an attribute that inlines compiled code", "@[inline] hook : Nat := 0", "inline");
        yield return new ProofLangCase("a delaborator on a recursive definition of a proof body", ProofLangCaseKind.Solution,
            "by\n  let rec @[delab app.f] hook : Lean.PrettyPrinter.Delaborator.Delab := default\n  simp", ATTRIBUTE, 2, "delab");
        yield return new ProofLangCase("an elaborator of a command on a declaration's own definition, written on one line", ProofLangCaseKind.Solution,
            DECLARATION + " where @[command_elab WitProof.report] hook : Lean.Elab.Command.CommandElab := fun _ => pure ()", ATTRIBUTE, 1, "command_elab");
    }

    private static IEnumerable<ProofLangCase> Listed()
    {
        yield return Pass("an attribute of the list", "@[simp] aux : Nat := 0");
        yield return Pass("two attributes of the list, one with its arguments", "@[simp, ext (iff := false)] aux : Nat := 0");
        yield return Pass("an attribute of the list made local", "@[local simp] aux : Nat := 0");
        yield return Pass("an attribute of the list made scoped", "@[scoped simp] aux : Nat := 0");
        yield return Where("an attribute of the list made local and scoped at once", "@[local scoped simp] aux : Nat := 0", "scoped");
        yield return Where("an attribute of the list made local twice", "@[local local simp] aux : Nat := 0", "local");
        yield return Where("a local attribute off the list", "@[local delab app.f] aux : Nat := 0", "delab");
        yield return Where("an attribute of the list erased", "@[-simp] aux : Nat := 0", "-");
    }

    private static ProofLangCase Where(string idea, string attributed, string construct)
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Solution, DECLARATION + "\nwhere\n  " + attributed, ATTRIBUTE, 3, construct);
    }

    private static ProofLangCase Pass(string idea, string attributed)
    {
        return new ProofLangCase(idea, ProofLangCaseKind.Solution, DECLARATION + "\nwhere\n  " + attributed, ProofLangCase.ACCEPTED);
    }

    #endregion
}
