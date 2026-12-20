using System.Buffers.Binary;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// The chunk filter of the PNGs <c>Render.FrameBatch.Annotated</c> puts in its archive. Blender's File Output
/// node writes IHDR, sRGB, gAMA, cHRM, eXIf, oFFs, pHYs, IDAT and IEND with every stamp off, and text, a
/// time or a named colour profile when a scene or a later Blender asks for them. The filter keeps
/// <see cref="KEPT"/> and drops every other chunk, so nothing but the image and its colour description
/// leaves the node. It also holds the file to what the archive promises: a well-formed, non-interlaced
/// 8-bit RGB PNG of the task's resolution, every chunk's CRC right, no critical chunk it does not know.
/// The kept chunks are copied byte for byte, in their order.
/// </summary>
internal static class RenderPngFilter
{
    #region Constants

    /// <summary>
    /// The chunks a filtered PNG keeps.
    /// </summary>
    public static readonly IReadOnlySet<string> KEPT = new HashSet<string>(StringComparer.Ordinal)
    {
        "IHDR", "IDAT", "IEND", "sRGB", "gAMA", "cHRM", "pHYs"
    };

    /// <summary>
    /// The PNG signature.
    /// </summary>
    public static readonly byte[] SIGNATURE = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private const int IHDR_LENGTH = 13;

    private const byte BIT_DEPTH = 8;

    private const byte COLOR_TYPE_RGB = 2;

    #endregion

    #region Functions

    /// <summary>
    /// Filters a PNG and checks it against the task's resolution.
    /// </summary>
    /// <param name="png">The PNG Blender wrote.</param>
    /// <param name="width">The task's width.</param>
    /// <param name="height">The task's height.</param>
    /// <returns>The status, and the filtered bytes when it is ok.</returns>
    public static RenderPngImage Filter(ReadOnlySpan<byte> png, int width, int height)
    {
        var dropped = new List<string>();
        if (png.Length < SIGNATURE.Length || !png[..SIGNATURE.Length].SequenceEqual(SIGNATURE))
            return Damaged(dropped);

        using var output = new MemoryStream(png.Length);
        output.Write(SIGNATURE);

        var position = SIGNATURE.Length;
        var index = 0;
        var ended = false;
        var idatSeen = false;
        var idatEnded = false;
        var status = RenderAnnotationStatus.OK;
        while (position < png.Length)
        {
            if (ended || png.Length - position < 12)
                return Damaged(dropped);

            var length = BinaryPrimitives.ReadUInt32BigEndian(png[position..]);
            if (length > (uint)(png.Length - position - 12))
                return Damaged(dropped);

            var chunk = png.Slice(position, 12 + (int)length);
            var type = chunk.Slice(4, 4);
            var data = chunk.Slice(8, (int)length);
            var crc = BinaryPrimitives.ReadUInt32BigEndian(chunk[(8 + (int)length)..]);
            if (!IsChunkType(type) || RenderCrc32.Compute(chunk.Slice(4, 4 + (int)length)) != crc)
                return Damaged(dropped);

            var name = System.Text.Encoding.ASCII.GetString(type);
            if (index == 0)
            {
                if (name != "IHDR" || length != IHDR_LENGTH)
                    return Damaged(dropped);
                status = CheckHeader(data, width, height);
                if (status == RenderAnnotationStatus.IMAGE_INVALID)
                    return Invalid(dropped);
            }
            else if (name == "IHDR")
                return Damaged(dropped);

            if (name == "IDAT")
            {
                if (idatEnded)
                    return Damaged(dropped);
                idatSeen = true;
            }
            else if (idatSeen)
                idatEnded = true;

            if (name == "IEND")
            {
                if (length != 0 || !idatSeen)
                    return Damaged(dropped);
                ended = true;
            }

            if (KEPT.Contains(name))
                output.Write(chunk);
            else if (IsCritical(name) && name != "PLTE")
                return Invalid(dropped);
            else
                dropped.Add(name);

            position += chunk.Length;
            index++;
        }

        if (!ended)
            return Damaged(dropped);

        if (status != RenderAnnotationStatus.OK)
            return new RenderPngImage(status, null, dropped);

        return new RenderPngImage(RenderAnnotationStatus.OK, output.ToArray(), dropped);
    }

    #endregion

    #region Tools

    private static string CheckHeader(ReadOnlySpan<byte> header, int width, int height)
    {
        var pngWidth = BinaryPrimitives.ReadUInt32BigEndian(header);
        var pngHeight = BinaryPrimitives.ReadUInt32BigEndian(header[4..]);
        var depth = header[8];
        var colorType = header[9];
        var compression = header[10];
        var filter = header[11];
        var interlace = header[12];

        if (compression != 0 || filter != 0 || interlace != 0 || depth != BIT_DEPTH || colorType != COLOR_TYPE_RGB)
            return RenderAnnotationStatus.IMAGE_INVALID;

        return pngWidth == (uint)width && pngHeight == (uint)height
            ? RenderAnnotationStatus.OK
            : RenderAnnotationStatus.SIZE_MISMATCH;
    }

    private static bool IsChunkType(ReadOnlySpan<byte> type)
    {
        foreach (var value in type)
        {
            if (value is not (>= (byte)'A' and <= (byte)'Z') and not (>= (byte)'a' and <= (byte)'z'))
                return false;
        }

        return true;
    }

    private static bool IsCritical(string name)
    {
        return char.IsUpper(name[0]);
    }

    /// <summary>
    /// A whole PNG of a format the archive does not take.
    /// </summary>
    private static RenderPngImage Invalid(List<string> dropped)
    {
        return new RenderPngImage(RenderAnnotationStatus.IMAGE_INVALID, null, dropped);
    }

    /// <summary>
    /// A file that is no whole PNG.
    /// </summary>
    private static RenderPngImage Damaged(List<string> dropped)
    {
        return new RenderPngImage(RenderAnnotationStatus.IMAGE_INVALID, null, dropped, Damaged: true);
    }

    #endregion
}
