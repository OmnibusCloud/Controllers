using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using OutWit.Controller.Render.Annotations;

namespace OutWit.Controller.Render.Tests.Mock;

/// <summary>
/// Writes small PNG files for the tests of the PNG filter and the annotator: an image of the given size,
/// depth and colour type, with the chunks Blender's File Output node writes around it (or others), so a
/// test can say which chunks a file has and in what order.
/// </summary>
internal static class RenderTestPng
{
    #region Constants

    /// <summary>
    /// The chunks Blender 5.1's File Output node writes around the image with every stamp off.
    /// </summary>
    public static readonly string[] BLENDER_CHUNKS = ["sRGB", "gAMA", "cHRM", "eXIf", "oFFs", "pHYs"];

    #endregion

    #region Functions

    /// <summary>
    /// A PNG: IHDR, the given chunks before the image, IDAT, the given chunks after it, IEND.
    /// </summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="before">The ancillary chunks before IDAT, by type.</param>
    /// <param name="after">The chunks between IDAT and IEND, by type.</param>
    /// <param name="depth">The bit depth.</param>
    /// <param name="colorType">The colour type (2: RGB).</param>
    /// <param name="interlace">The interlace method.</param>
    /// <param name="salt">Varies the pixels.</param>
    /// <returns>The file.</returns>
    public static byte[] Build(int width, int height, IEnumerable<string>? before = null, IEnumerable<string>? after = null,
        byte depth = 8, byte colorType = 2, byte interlace = 0, int salt = 0)
    {
        using var output = new MemoryStream();
        output.Write(RenderPngFilter.SIGNATURE);

        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
        header[8] = depth;
        header[9] = colorType;
        header[12] = interlace;
        WriteChunk(output, "IHDR", header);

        foreach (var type in before ?? [])
            WriteChunk(output, type, ChunkData(type));

        WriteChunk(output, "IDAT", ImageData(width, height, depth, colorType, salt));

        foreach (var type in after ?? [])
            WriteChunk(output, type, ChunkData(type));

        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    /// <summary>
    /// One chunk: its length, type, data and CRC.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="data">The data.</param>
    /// <returns>The chunk's bytes.</returns>
    public static byte[] Chunk(string type, byte[] data)
    {
        using var output = new MemoryStream();
        WriteChunk(output, type, data);
        return output.ToArray();
    }

    /// <summary>
    /// The chunk types of a PNG, in order.
    /// </summary>
    /// <param name="png">The file.</param>
    /// <returns>The types.</returns>
    public static List<string> ChunkTypes(byte[] png)
    {
        var types = new List<string>();
        var position = RenderPngFilter.SIGNATURE.Length;
        while (position + 8 <= png.Length)
        {
            var length = (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(position));
            types.Add(Encoding.ASCII.GetString(png, position + 4, 4));
            position += 12 + length;
        }

        return types;
    }

    #endregion

    #region Tools

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        var typeBytes = Encoding.ASCII.GetBytes(type);
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(length, (uint)data.Length);
        output.Write(length);
        output.Write(typeBytes);
        output.Write(data);

        var crcInput = new byte[4 + data.Length];
        typeBytes.CopyTo(crcInput, 0);
        data.CopyTo(crcInput, 4);
        Span<byte> crc = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, RenderCrc32.Compute(crcInput));
        output.Write(crc);
    }

    private static byte[] ChunkData(string type)
    {
        return type switch
        {
            "sRGB" => [0],
            "gAMA" => [0, 0, 0xB1, 0x8F],
            "cHRM" => new byte[32],
            "pHYs" => [0, 0, 0x0B, 0x12, 0, 0, 0x0B, 0x12, 1],
            "oFFs" => new byte[9],
            "tIME" => [0x07, 0xEA, 12, 11, 7, 30, 0],
            "tEXt" => Encoding.Latin1.GetBytes("File\0/work/scene.blend"),
            "iTXt" => Encoding.UTF8.GetBytes("Hostname\0\0\0\0\0a-machine"),
            "iCCP" => [.. Encoding.Latin1.GetBytes("A profile\0"), 0, .. ZlibOf([1, 2, 3])],
            _ => Encoding.ASCII.GetBytes("data of " + type)
        };
    }

    private static byte[] ImageData(int width, int height, byte depth, byte colorType, int salt)
    {
        var channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => 3 };
        var stride = (width * channels * depth + 7) / 8;
        var raw = new byte[(stride + 1) * height];
        for (var y = 0; y < height; y++)
        {
            for (var i = 0; i < stride; i++)
                raw[y * (stride + 1) + 1 + i] = (byte)((y * 31 + i * 7 + salt) & 0xFF);
        }

        return ZlibOf(raw);
    }

    private static byte[] ZlibOf(byte[] raw)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(raw);

        return output.ToArray();
    }

    #endregion
}
