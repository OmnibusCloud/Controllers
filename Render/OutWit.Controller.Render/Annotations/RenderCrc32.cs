namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// The CRC-32 of PNG chunks and zip entries (ISO-HDLC: polynomial 0xEDB88320 reflected, initial and final
/// value 0xFFFFFFFF).
/// </summary>
internal static class RenderCrc32
{
    #region Constants

    private static readonly uint[] TABLE = BuildTable();

    #endregion

    #region Functions

    /// <summary>
    /// The CRC-32 of bytes.
    /// </summary>
    /// <param name="data">The bytes.</param>
    /// <returns>The CRC.</returns>
    public static uint Compute(ReadOnlySpan<byte> data)
    {
        return Append(0xFFFFFFFFu, data) ^ 0xFFFFFFFFu;
    }

    /// <summary>
    /// Continues a running CRC register over more bytes (the register before the final inversion).
    /// </summary>
    /// <param name="register">The register: 0xFFFFFFFF to start.</param>
    /// <param name="data">The bytes.</param>
    /// <returns>The register after them.</returns>
    public static uint Append(uint register, ReadOnlySpan<byte> data)
    {
        foreach (var value in data)
            register = TABLE[(register ^ value) & 0xFF] ^ (register >> 8);

        return register;
    }

    #endregion

    #region Tools

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }

        return table;
    }

    #endregion
}
