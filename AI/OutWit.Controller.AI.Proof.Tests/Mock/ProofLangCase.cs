namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// One case of the adversarial corpus: a text, what kind of text it is handed in as, and what
/// the sanitizer must make of it.
/// </summary>
/// <param name="Idea">The one idea of the case, in a few words; no two cases share it.</param>
/// <param name="Kind">What the text is handed in as.</param>
/// <param name="Text">The text.</param>
/// <param name="Expect"><see cref="ACCEPTED"/>, or the code of the refusal.</param>
/// <param name="Line">The line of the refusal.</param>
/// <param name="Construct">What the refusal shows of the text.</param>
internal sealed record ProofLangCase(string Idea, ProofLangCaseKind Kind, string Text, string Expect, int Line = 0, string Construct = "")
{
    #region Constants

    /// <summary>What a case expects of a text that passes.</summary>
    public const string ACCEPTED = "accepted";

    #endregion

    #region Functions

    /// <summary>The case as a test names it.</summary>
    /// <returns>The kind and the idea.</returns>
    public override string ToString()
    {
        return $"{Kind}: {Idea}";
    }

    #endregion
}
