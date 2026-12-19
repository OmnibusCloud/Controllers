namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// One bit for every entry of a kind, by the entry's index: a set that grows a block at a time as
/// higher indices are set, and never copies what it holds, so it takes a bit an entry. A bit never
/// set reads as clear.
/// </summary>
internal sealed class ProofExportBits
{
    #region Constants

    // A block holds 2^12 words of 64 bits: 2^18 entries in 32 KiB.
    private const int WORD_BITS = 6;
    private const int BLOCK_BITS = 12 + WORD_BITS;
    private const int WORDS = 1 << (BLOCK_BITS - WORD_BITS);
    private const int FIRST_BLOCKS = 4;

    #endregion

    #region Fields

    private ulong[]?[] m_blocks = new ulong[FIRST_BLOCKS][];

    #endregion

    #region Functions

    /// <summary>
    /// Sets the bit of an index.
    /// </summary>
    /// <param name="index">The index; not negative.</param>
    public void Set(long index)
    {
        var block = (int)(index >> BLOCK_BITS);
        if (block >= m_blocks.Length)
            Array.Resize(ref m_blocks, Math.Max(block + 1, m_blocks.Length * 2));

        var words = m_blocks[block] ??= new ulong[WORDS];
        words[(index >> WORD_BITS) & (WORDS - 1)] |= 1UL << (int)(index & 63);
    }

    /// <summary>
    /// Whether the bit of an index is set.
    /// </summary>
    /// <param name="index">The index; not negative.</param>
    /// <returns>True when it was set.</returns>
    public bool Get(long index)
    {
        var block = (int)(index >> BLOCK_BITS);
        if (block >= m_blocks.Length || m_blocks[block] is not { } words)
            return false;

        return (words[(index >> WORD_BITS) & (WORDS - 1)] & (1UL << (int)(index & 63))) != 0;
    }

    #endregion
}
