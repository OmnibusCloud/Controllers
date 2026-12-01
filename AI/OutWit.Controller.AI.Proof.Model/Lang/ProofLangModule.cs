namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// One module of a <c>replay</c> challenge as the sanitizer accepted it, with what a caller
/// holds it to: the modules it imports and the theorems it declares.
/// </summary>
public sealed class ProofLangModule
{
    #region Constructors

    internal ProofLangModule(string text, IReadOnlyList<string> imports, IReadOnlyList<string> theorems)
    {
        Text = text;
        Imports = imports;
        Theorems = theorems;
    }

    #endregion

    #region Properties

    /// <summary>The text, as it came.</summary>
    public string Text { get; }

    /// <summary>The modules the text imports, in its order; each is one the caller allowed.</summary>
    public IReadOnlyList<string> Imports { get; }

    /// <summary>
    /// The full names of the theorems the text declares, in its order, with the namespaces they
    /// stand in. A part that is no plain part of a name is written between guillemets.
    /// </summary>
    public IReadOnlyList<string> Theorems { get; }

    #endregion
}
