namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// One number for every entry of a kind, by the entry's index: a list that grows a block at a time
/// and never copies what it holds, so it takes the number's size an entry and no more while it grows.
/// An index is written once, in order, and read any number of times after.
/// </summary>
/// <typeparam name="T">The number: <see cref="int"/>, <see cref="long"/>.</typeparam>
internal sealed class ProofExportInts<T> where T : unmanaged
{
    #region Constants

    private const int BLOCK_BITS = 12;
    private const int BLOCK_LENGTH = 1 << BLOCK_BITS;
    private const int BLOCK_MASK = BLOCK_LENGTH - 1;
    private const int FIRST_BLOCKS = 16;

    #endregion

    #region Fields

    private T[][] m_blocks = new T[FIRST_BLOCKS][];

    #endregion

    #region Functions

    /// <summary>
    /// Appends the value of the next index.
    /// </summary>
    /// <param name="value">The value.</param>
    public void Add(T value)
    {
        var block = (int)(Count >> BLOCK_BITS);
        if (block == m_blocks.Length)
            Array.Resize(ref m_blocks, m_blocks.Length * 2);

        m_blocks[block] ??= new T[BLOCK_LENGTH];
        m_blocks[block][Count & BLOCK_MASK] = value;
        Count++;
    }

    #endregion

    #region Properties

    /// <summary>The value of an index below <see cref="Count"/>.</summary>
    /// <param name="index">The index.</param>
    public T this[long index] => m_blocks[index >> BLOCK_BITS][index & BLOCK_MASK];

    /// <summary>How many values the list holds.</summary>
    public long Count { get; private set; }

    #endregion
}
