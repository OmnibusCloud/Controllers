namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// The CRC-32 of zip entries and PNG chunks (ISO-HDLC: polynomial 0xEDB88320 reflected, initial and
/// final value 0xFFFFFFFF).
/// </summary>
public static class VisionCrc32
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
        var register = 0xFFFFFFFFu;
        foreach (var value in data)
            register = TABLE[(register ^ value) & 0xFF] ^ (register >> 8);

        return register ^ 0xFFFFFFFFu;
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
