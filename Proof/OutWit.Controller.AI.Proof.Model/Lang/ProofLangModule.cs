namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// One module of a <c>replay</c> challenge as the sanitizer accepted it, with what a caller
/// holds it to: the modules it imports and the theorems it declares; and whether it is a file of
/// Lean's module system and defines notation.
/// </summary>
public sealed class ProofLangModule
{
    #region Constructors

    internal ProofLangModule(string text, IReadOnlyList<string> imports, IReadOnlyList<string> theorems, bool isModule, bool definesNotation)
    {
        Text = text;
        Imports = imports;
        Theorems = theorems;
        IsModule = isModule;
        DefinesNotation = definesNotation;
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

    /// <summary>
    /// Whether the text is a file of Lean's module system: it starts with <c>module</c>. Lean elaborates it as a module
    /// (its imports give their public part only) and writes its compiled module in the module system's parts.
    /// </summary>
    public bool IsModule { get; }

    /// <summary>
    /// Whether the text defines notation of its own (<c>notation</c>, <c>notation3</c>): the statements of this module
    /// and of the modules after it are read with that notation.
    /// </summary>
    public bool DefinesNotation { get; }

    #endregion
}
