namespace OutWit.Controller.AI.Proof.Model.Lang;

/// <summary>
/// The lines one part takes in an assembled text.
/// </summary>
/// <param name="First">The part's first line (the first line of the text is 1); 0 when the text has no such part.</param>
/// <param name="Last">The part's last line; 0 when the text has no such part.</param>
public readonly record struct ProofLangSpan(int First, int Last)
{
    #region Functions

    /// <summary>Whether a line of the text belongs to the part.</summary>
    /// <param name="line">The line (the first line of the text is 1).</param>
    /// <returns>True when the line is one of the part's.</returns>
    public bool Contains(int line)
    {
        return First > 0 && line >= First && line <= Last;
    }

    #endregion

    #region Properties

    /// <summary>Whether the text has no such part.</summary>
    public bool IsEmpty => First == 0;

    /// <summary>How many lines the part takes.</summary>
    public int Lines => IsEmpty ? 0 : Last - First + 1;

    #endregion
}
