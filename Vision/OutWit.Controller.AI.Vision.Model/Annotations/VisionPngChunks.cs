using System.Buffers.Binary;
using System.Text;

namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// A PNG of an images archive held to what the archive promises, from its chunk headers alone (the
/// image data is never inflated): the signature; chunks that follow each other to the end of the file,
/// each of four letters with its CRC right; IHDR first, the image data in one run, IEND last and
/// empty; only the chunks Render keeps (<see cref="KEPT"/>); a non-interlaced 8-bit RGB image of the
/// task's resolution.
/// </summary>
public static class VisionPngChunks
{
    #region Constants

    /// <summary>The chunks Render keeps in a PNG of the archive; it drops every other.</summary>
    public static readonly IReadOnlyList<string> KEPT = ["IHDR", "IDAT", "IEND", "sRGB", "gAMA", "cHRM", "pHYs"];

    /// <summary>The PNG signature.</summary>
    public static readonly byte[] SIGNATURE = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private const int HEADER_LENGTH = 13;

    private const byte BIT_DEPTH = 8;

    private const byte COLOR_TYPE_RGB = 2;

    #endregion

    #region Functions

    /// <summary>
    /// Holds a PNG to the archive's rules.
    /// </summary>
    /// <param name="png">The PNG's bytes.</param>
    /// <param name="width">The task's width.</param>
    /// <param name="height">The task's height.</param>
    /// <param name="chunks">The chunk types, in file order, as far as they were read.</param>
    /// <returns>One of <see cref="VisionArchiveWords"/>'s PNG words; null when the PNG holds.</returns>
    public static string? Check(ReadOnlySpan<byte> png, int width, int height, out IReadOnlyList<string> chunks)
    {
        var names = new List<string>();
        chunks = names;
        if (png.Length < SIGNATURE.Length || !png[..SIGNATURE.Length].SequenceEqual(SIGNATURE))
            return VisionArchiveWords.PNG_SIGNATURE;

        var position = SIGNATURE.Length;
        var idatSeen = false;
        var idatEnded = false;
        var ended = false;
        string? format = null;
        while (position < png.Length)
        {
            if (ended || png.Length - position < 12)
                return VisionArchiveWords.PNG_STRUCTURE;

            var length = BinaryPrimitives.ReadUInt32BigEndian(png[position..]);
            if (length > (uint)(png.Length - position - 12))
                return VisionArchiveWords.PNG_STRUCTURE;

            var type = png.Slice(position + 4, 4);
            var data = png.Slice(position + 8, (int)length);
            var crc = BinaryPrimitives.ReadUInt32BigEndian(png[(position + 8 + (int)length)..]);
            if (!IsLetters(type) || VisionCrc32.Compute(png.Slice(position + 4, 4 + (int)length)) != crc)
                return VisionArchiveWords.PNG_STRUCTURE;

            var name = Encoding.ASCII.GetString(type);
            names.Add(name);
            if (names.Count == 1)
            {
                if (name != "IHDR" || length != HEADER_LENGTH)
                    return VisionArchiveWords.PNG_STRUCTURE;
                format = Header(data, width, height);
            }
            else if (name == "IHDR")
                return VisionArchiveWords.PNG_STRUCTURE;

            if (name == "IDAT")
            {
                if (idatEnded)
                    return VisionArchiveWords.PNG_STRUCTURE;
                idatSeen = true;
            }
            else if (idatSeen)
                idatEnded = true;

            if (name == "IEND")
            {
                if (length != 0 || !idatSeen)
                    return VisionArchiveWords.PNG_STRUCTURE;
                ended = true;
            }

            position += 12 + (int)length;
        }

        if (!ended)
            return VisionArchiveWords.PNG_STRUCTURE;

        if (names.Any(name => !KEPT.Contains(name)))
            return VisionArchiveWords.PNG_CHUNK;

        return format;
    }

    #endregion

    #region Tools

    private static string? Header(ReadOnlySpan<byte> header, int width, int height)
    {
        var pngWidth = BinaryPrimitives.ReadUInt32BigEndian(header);
        var pngHeight = BinaryPrimitives.ReadUInt32BigEndian(header[4..]);
        if (header[8] != BIT_DEPTH || header[9] != COLOR_TYPE_RGB || header[10] != 0 || header[11] != 0 || header[12] != 0)
            return VisionArchiveWords.PNG_FORMAT;

        return pngWidth == (uint)width && pngHeight == (uint)height ? null : VisionArchiveWords.PNG_SIZE;
    }

    private static bool IsLetters(ReadOnlySpan<byte> type)
    {
        foreach (var value in type)
        {
            if (value is not (>= (byte)'A' and <= (byte)'Z') and not (>= (byte)'a' and <= (byte)'z'))
                return false;
        }

        return true;
    }

    #endregion
}
