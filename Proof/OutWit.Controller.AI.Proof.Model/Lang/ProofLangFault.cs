namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The place where a Lean text stops being readable with certainty, or breaks a rule: where it
/// is, which stretch of the text it is about, the rule's code and a sentence.
/// </summary>
/// <param name="Offset">Where the stretch starts in the text.</param>
/// <param name="Length">How many units of the text the stretch takes; 0 when the fault is about no stretch.</param>
/// <param name="Line">The line the stretch starts on (the first line is 1).</param>
/// <param name="Code">The code of the rule (<see cref="ProofRefusalCodes"/>).</param>
/// <param name="Reason">What is wrong, in a sentence that holds nothing of the text.</param>
/// <param name="Place">
/// Where the fault stands among the faults of a text, when that is not where its stretch starts:
/// an option that may not be set stands where its <c>set_option</c> does. -1: at its stretch.
/// </param>
internal readonly record struct ProofLangFault(int Offset, int Length, int Line, string Code, string Reason, int Place = -1)
{
    #region Properties

    /// <summary>The place the fault is ordered by: of two faults of a text, the one that stands first is the refusal.</summary>
    public int Order => Place < 0 ? Offset : Place;

    #endregion
}
