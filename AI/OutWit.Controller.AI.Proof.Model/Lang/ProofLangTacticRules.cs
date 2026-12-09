namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The tactic blocks of a module of a <c>replay</c> challenge. A tactic runs while Lean reads the text, and many run code
/// the text gives them: a decision procedure compiled and run natively (<c>decide</c> with its <c>native</c> field set
/// through a configuration term), configuration terms compiled and run (<c>linarith</c>'s oracle, preprocessors and
/// discharger), definitions of the text run as tactics (<c>aesop (add ... tactic t)</c>), terms of the text evaluated
/// (<c>plausible</c>, <c>trace</c>, <c>inclusion</c> and their kin). So a module's tactic block is only <c>by sorry</c> or
/// <c>by</c> and one tactic of <see cref="ProofLangModuleWords.TACTICS"/>, with no argument: behind it stands the end of
/// the text, the start of the next command, a closing bracket or a comma. <c>decreasing_by</c>, which takes tactics, is
/// refused. A theorem's body keeps its own rule (<c>sorry</c> or <c>by sorry</c>).
/// </summary>
internal static class ProofLangTacticRules
{
    #region Constants

    private const string BY = ProofLangWords.BY;
    private const string DECREASING_BY = "decreasing_by";

    private const string TACTIC = "A tactic block of a challenge's module is `by sorry`, or `by` and one tactic of a short list (volume_tac, infer_instance) with nothing behind it: other tactics can compile and run code of the text.";

    /// <summary>What may stand behind a tactic block inside a term: a closing bracket or a comma.</summary>
    private static readonly string[] BEHIND = [")", "]", "}", "\u27e9", "\u2984", ","];

    #endregion

    #region Functions

    /// <summary>
    /// The first tactic block of a module that is not of the one shape a module's tactic block has.
    /// </summary>
    /// <param name="text">The text as the lexer read it.</param>
    /// <param name="commands">Its commands.</param>
    /// <returns>The fault at the first token of the block behind <c>by</c> (or at <c>by</c> when nothing follows it); null when every block passes.</returns>
    public static ProofLangFault? First(ProofLangText text, List<ProofLangCommand> commands)
    {
        var starts = commands.Select(command => command.Start).ToHashSet();
        var count = text.Code.Length;
        for (var at = 0; at < count; at++)
        {
            var token = text.CodeToken(at);
            if (text.IsWord(token, DECREASING_BY))
                return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, TACTIC);

            if (!text.IsWord(token, BY))
                continue;

            if (at + 1 >= count)
                return ProofLangRules.Fault(token, ProofRefusalCodes.COMMAND_NOT_ALLOWED, TACTIC);

            var tactic = text.CodeToken(at + 1);
            if (!text.IsWord(tactic, ProofLangWords.SORRY) && !(text.IsWord(tactic) && text.IsIn(tactic, ProofLangModuleWords.TACTICS)))
                return ProofLangRules.Fault(tactic, ProofRefusalCodes.COMMAND_NOT_ALLOWED, TACTIC);

            var behind = at + 2;
            if (behind < count && !starts.Contains(behind) && !IsIn(text, text.CodeToken(behind), BEHIND))
                return ProofLangRules.Fault(text.CodeToken(behind), ProofRefusalCodes.COMMAND_NOT_ALLOWED, TACTIC);
        }

        return null;
    }

    #endregion

    #region Tools

    private static bool IsIn(ProofLangText text, ProofLangToken token, string[] symbols)
    {
        foreach (var symbol in symbols)
        {
            if (text.IsSymbol(token, symbol))
                return true;
        }

        return false;
    }

    #endregion
}
