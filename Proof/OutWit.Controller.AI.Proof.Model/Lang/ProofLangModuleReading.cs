namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// What the rules of a module of a <c>replay</c> challenge gather while they read it: the modules it imports and the
/// theorems it declares, whether it is a file of Lean's module system and whether it defines notation, and the strings
/// that are atoms of its notations (by where they start), which no rule of strings reads as anything but text.
/// </summary>
internal sealed class ProofLangModuleReading
{
    #region Properties

    /// <summary>The modules the text imports, in its order.</summary>
    public List<string> Imports { get; } = [];

    /// <summary>The full names of the theorems the text declares, in its order.</summary>
    public List<string> Theorems { get; } = [];

    /// <summary>Where the strings start that are atoms of a notation's head.</summary>
    public HashSet<int> Atoms { get; } = [];

    /// <summary>Whether the text starts with <c>module</c>: a file of Lean's module system.</summary>
    public bool IsModule { get; set; }

    /// <summary>Whether the text defines notation of its own.</summary>
    public bool DefinesNotation { get; set; }

    #endregion
}
