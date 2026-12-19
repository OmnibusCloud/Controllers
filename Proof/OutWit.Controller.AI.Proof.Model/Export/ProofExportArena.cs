namespace OutWit.Controller.AI.Proof.Model.Export;

/// <summary>
/// Bytes appended one after the other, kept in blocks that are never copied: the texts of an export's
/// names, each read back by where it starts and how long it is.
/// </summary>
internal sealed class ProofExportArena
{
    #region Constants

    private const int BLOCK_BITS = 14;
    private const int BLOCK_LENGTH = 1 << BLOCK_BITS;
    private const int BLOCK_MASK = BLOCK_LENGTH - 1;
    private const int FIRST_BLOCKS = 16;

    #endregion

    #region Fields

    private byte[][] m_blocks = new byte[FIRST_BLOCKS][];

    #endregion

    #region Functions

    /// <summary>
    /// Appends bytes.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>Where they start.</returns>
    public long Append(ReadOnlySpan<byte> bytes)
    {
        var start = Count;
        while (bytes.Length > 0)
        {
            var block = (int)(Count >> BLOCK_BITS);
            if (block == m_blocks.Length)
                Array.Resize(ref m_blocks, m_blocks.Length * 2);

            var target = m_blocks[block] ??= new byte[BLOCK_LENGTH];
            var at = (int)(Count & BLOCK_MASK);
            var taken = Math.Min(bytes.Length, BLOCK_LENGTH - at);
            bytes[..taken].CopyTo(target.AsSpan(at));
            bytes = bytes[taken..];
            Count += taken;
        }

        return start;
    }

    /// <summary>
    /// Reads bytes back.
    /// </summary>
    /// <param name="start">Where they start.</param>
    /// <param name="length">How many.</param>
    /// <returns>The bytes.</returns>
    public byte[] Read(long start, int length)
    {
        var bytes = new byte[length];
        var written = 0;
        while (written < length)
        {
            var at = start + written;
            var source = m_blocks[at >> BLOCK_BITS];
            var offset = (int)(at & BLOCK_MASK);
            var taken = Math.Min(length - written, BLOCK_LENGTH - offset);
            source.AsSpan(offset, taken).CopyTo(bytes.AsSpan(written));
            written += taken;
        }

        return bytes;
    }

    #endregion

    #region Properties

    /// <summary>The bytes appended.</summary>
    public long Count { get; private set; }

    #endregion
}
