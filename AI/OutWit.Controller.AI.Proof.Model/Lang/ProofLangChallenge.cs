namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The challenge of a <c>check</c> item as the sanitizer accepted it: one theorem that ends with
/// <c>:= sorry</c> or <c>:= by sorry</c>. Only the sanitizer makes one, so whatever takes a
/// challenge of this type takes a text that passed.
/// </summary>
public sealed class ProofLangChallenge
{
    #region Constructors

    internal ProofLangChallenge(string text, string name, int headLength)
    {
        Text = text;
        Name = name;
        HeadLength = headLength;
    }

    #endregion

    #region Properties

    /// <summary>The text, as it came.</summary>
    public string Text { get; }

    /// <summary>The name of the theorem, its parts joined with dots.</summary>
    public string Name { get; }

    /// <summary>
    /// How much of the text is the theorem's head: everything up to and including its first
    /// <c>:=</c> outside brackets, behind which the challenge has <c>sorry</c> and a proof body
    /// is put.
    /// </summary>
    public int HeadLength { get; }

    #endregion
}
