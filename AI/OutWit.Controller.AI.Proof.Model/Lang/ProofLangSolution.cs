namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The solution of a <c>check</c> item as the sanitizer accepted it, for its challenge: a proof
/// body, or one declaration of the challenge's name. Only the sanitizer makes one, so the
/// assembler, which takes this type and no text, takes only what passed.
/// </summary>
public sealed class ProofLangSolution
{
    #region Constructors

    internal ProofLangSolution(ProofLangChallenge challenge, string text, bool isDeclaration)
    {
        Challenge = challenge;
        Text = text;
        IsDeclaration = isDeclaration;
    }

    #endregion

    #region Properties

    /// <summary>The challenge the solution was accepted for.</summary>
    public ProofLangChallenge Challenge { get; }

    /// <summary>The text, as it came.</summary>
    public string Text { get; }

    /// <summary>
    /// True when the text is a whole declaration (<c>theorem</c> or <c>lemma</c> of the
    /// challenge's name); false when it is a proof body, which stands behind the challenge's head.
    /// </summary>
    public bool IsDeclaration { get; }

    #endregion
}
