namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// One entry of the namespaces an item opens, as the sanitizer accepted it: what stands behind
/// the word <c>open</c> on one line. It is names (<c>Nat Real</c>), <c>scoped</c> and names, a
/// namespace and names of it in parentheses (<c>Nat (gcd lcm)</c>), or a namespace,
/// <c>hiding</c> and names. Only the sanitizer makes one.
/// </summary>
public sealed class ProofLangOpen
{
    #region Constructors

    internal ProofLangOpen(string text)
    {
        Text = text;
    }

    #endregion

    #region Functions

    /// <summary>The entry.</summary>
    /// <returns>The entry as the assembler writes it.</returns>
    public override string ToString()
    {
        return Text;
    }

    #endregion

    #region Properties

    /// <summary>
    /// The entry as the assembler writes it behind <c>open</c>: its words as they came, with one
    /// blank between two of them.
    /// </summary>
    public string Text { get; }

    #endregion
}
