namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>One entry of an images archive, as its central directory and its local header describe it.</summary>
/// <param name="Name">The entry's name (ASCII as Render writes it; read as Latin-1 otherwise).</param>
/// <param name="Crc">The CRC-32 the central directory names.</param>
/// <param name="CompressedSize">The stored bytes.</param>
/// <param name="Size">The bytes once expanded (equal for a stored entry).</param>
/// <param name="Offset">Where its local header starts.</param>
/// <param name="Method">The compression method (0: stored).</param>
/// <param name="Flags">The general purpose flags.</param>
/// <param name="Time">The DOS time of the central directory.</param>
/// <param name="Date">The DOS date of the central directory.</param>
/// <param name="Extra">The central directory's extra field.</param>
/// <param name="Comment">The entry's comment.</param>
/// <param name="Attributes">The external attributes.</param>
/// <param name="LocalTime">The DOS time of the local header.</param>
/// <param name="LocalDate">The DOS date of the local header.</param>
/// <param name="LocalExtra">The local header's extra field.</param>
/// <param name="DataOffset">Where the entry's bytes start.</param>
internal sealed record VisionLiveZipEntry(
    string Name,
    uint Crc,
    uint CompressedSize,
    uint Size,
    uint Offset,
    ushort Method,
    ushort Flags,
    ushort Time,
    ushort Date,
    byte[] Extra,
    byte[] Comment,
    uint Attributes,
    ushort LocalTime,
    ushort LocalDate,
    byte[] LocalExtra,
    long DataOffset);
