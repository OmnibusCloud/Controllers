namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// A name a caller handed in, as the sanitizer accepted it: one Lean name of plain parts that is
/// no keyword. Only the sanitizer makes one.
/// </summary>
public sealed class ProofLangName
{
    #region Constructors

    internal ProofLangName(string value)
    {
        Value = value;
    }

    #endregion

    #region Functions

    /// <summary>The name.</summary>
    /// <returns>The name, as it came.</returns>
    public override string ToString()
    {
        return Value;
    }

    #endregion

    #region Properties

    /// <summary>The name, as it came.</summary>
    public string Value { get; }

    #endregion
}
