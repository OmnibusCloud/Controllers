namespace OutWit.Controller.AI.Proof.Model.ItemSet;

/// <summary>
/// Where a JSON string's content stands in its line, between the quotes. A text is made of it only when
/// a row has come far enough for the language layer to read it, so a refused line costs no text.
/// </summary>
internal readonly struct ProofItemSetPlace
{
    #region Constructors

    /// <summary>Creates a place.</summary>
    /// <param name="offset">The first byte behind the opening quote.</param>
    /// <param name="length">The bytes up to the closing quote.</param>
    public ProofItemSetPlace(int offset, int length)
    {
        Offset = offset;
        Length = length;
    }

    #endregion

    #region Functions

    /// <summary>The string's bytes as the line writes them, escapes and all.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The bytes.</returns>
    public ReadOnlySpan<byte> Of(ReadOnlySpan<byte> line)
    {
        return line.Slice(Offset, Length);
    }

    #endregion

    #region Properties

    /// <summary>The first byte behind the opening quote.</summary>
    public int Offset { get; }

    /// <summary>The bytes up to the closing quote.</summary>
    public int Length { get; }

    #endregion
}
