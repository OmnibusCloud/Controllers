using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using OutWit.Controller.AI.Vision.Model.Annotations;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// Images archives and PNGs as Render's <c>Render.FrameBatch.Annotated</c> writes them, and the same with one thing wrong: a zip
/// of stored entries <c>images/frame_&lt;9 digits&gt;.png</c>, 1980-01-01 00:00, no extra field, no comment,
/// no data descriptor; a PNG of IHDR, the chunks Blender's File Output node writes that Render keeps,
/// IDAT and IEND. What these write is held to Render's own checker of the format
/// (<c>annotations.read_archive</c>, <c>png_chunks</c>) by the build server's Python step.
/// </summary>
internal static class VisionTestArchive
{
    #region Constants

    /// <summary>The chunks Blender's File Output node writes before the image data that Render keeps.</summary>
    public static readonly string[] KEPT_BEFORE = ["sRGB", "gAMA", "cHRM", "pHYs"];

    private const ushort DOS_DATE = (0 << 9) | (1 << 5) | 1;

    #endregion

    #region Functions

    /// <summary>
    /// A PNG: IHDR, the given chunks, the image data (one IDAT of a real deflate stream of a gradient),
    /// IEND.
    /// </summary>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="before">The chunks between IHDR and IDAT, by type (each with a few bytes of data).</param>
    /// <param name="depth">The bit depth in IHDR.</param>
    /// <param name="colorType">The colour type in IHDR.</param>
    /// <param name="salt">Makes the pixels another image's.</param>
    /// <returns>The PNG's bytes.</returns>
    public static byte[] Png(int width, int height, string[]? before = null, byte depth = 8, byte colorType = 2, int salt = 0)
    {
        using var png = new MemoryStream();
        png.Write(VisionPngChunks.SIGNATURE);

        var header = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4), (uint)height);
        header[8] = depth;
        header[9] = colorType;
        png.Write(Chunk("IHDR", header));

        foreach (var type in before ?? KEPT_BEFORE)
            png.Write(Chunk(type, Encoding.ASCII.GetBytes($"{type}-data")));

        using var raw = new MemoryStream();
        for (var y = 0; y < height; y++)
        {
            raw.WriteByte(0);
            for (var x = 0; x < width * 3; x++)
                raw.WriteByte((byte)(x + y + salt));
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
            zlib.Write(raw.ToArray());

        png.Write(Chunk("IDAT", compressed.ToArray()));
        png.Write(Chunk("IEND", []));
        return png.ToArray();
    }

    /// <summary>
    /// A PNG chunk: length, type, data, CRC.
    /// </summary>
    /// <param name="type">Its four letters.</param>
    /// <param name="data">Its data.</param>
    /// <returns>The chunk's bytes.</returns>
    public static byte[] Chunk(string type, byte[] data)
    {
        var chunk = new byte[12 + data.Length];
        BinaryPrimitives.WriteUInt32BigEndian(chunk, (uint)data.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(chunk, 4);
        data.CopyTo(chunk, 8);
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + data.Length), VisionCrc32.Compute(chunk.AsSpan(4, 4 + data.Length)));
        return chunk;
    }

    /// <summary>
    /// An archive of entries, written as Render writes one unless a knob says otherwise.
    /// </summary>
    /// <param name="entries">The entries' names and bytes, in the archive's order.</param>
    /// <param name="knobs">What to write wrong; nothing when null.</param>
    /// <returns>The archive's bytes.</returns>
    public static byte[] Zip(IReadOnlyList<(string Name, byte[] Data)> entries, VisionTestArchiveKnobs? knobs = null)
    {
        knobs ??= new VisionTestArchiveKnobs();
        using var output = new MemoryStream();
        using var central = new MemoryStream();
        foreach (var (name, data) in entries)
        {
            var nameBytes = Encoding.ASCII.GetBytes(name);
            var crc = VisionCrc32.Compute(data) ^ (knobs.WrongCrc ? 1u : 0u);
            var offset = (uint)output.Length;
            var extra = knobs.ExtraField ? new byte[] { 0x55, 0x54, 0x01, 0x00, 0x00 } : [];

            var local = new byte[30];
            BinaryPrimitives.WriteUInt32LittleEndian(local, 0x04034B50);
            BinaryPrimitives.WriteUInt16LittleEndian(local.AsSpan(4), 10);
            BinaryPrimitives.WriteUInt16LittleEndian(local.AsSpan(6), knobs.Flags);
            BinaryPrimitives.WriteUInt16LittleEndian(local.AsSpan(8), knobs.Method);
            BinaryPrimitives.WriteUInt16LittleEndian(local.AsSpan(10), knobs.Time);
            BinaryPrimitives.WriteUInt16LittleEndian(local.AsSpan(12), DOS_DATE);
            BinaryPrimitives.WriteUInt32LittleEndian(local.AsSpan(14), crc);
            BinaryPrimitives.WriteUInt32LittleEndian(local.AsSpan(18), (uint)data.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(local.AsSpan(22), (uint)data.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(local.AsSpan(26), (ushort)nameBytes.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(local.AsSpan(28), (ushort)extra.Length);
            output.Write(local);
            output.Write(nameBytes);
            output.Write(extra);
            output.Write(data);
            if (knobs.GapAfterEntries)
                output.WriteByte(0);

            var entry = new byte[46];
            BinaryPrimitives.WriteUInt32LittleEndian(entry, 0x02014B50);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(4), 20);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(6), 10);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(8), knobs.Flags);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(10), knobs.Method);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(12), knobs.Time);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(14), DOS_DATE);
            BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(16), crc);
            BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(20), (uint)data.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(24), (uint)data.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(28), (ushort)nameBytes.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(30), (ushort)extra.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(32), (ushort)(knobs.EntryComment ? 1 : 0));
            BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(38), knobs.ExternalAttributes);
            BinaryPrimitives.WriteUInt32LittleEndian(entry.AsSpan(42), offset);
            central.Write(entry);
            central.Write(nameBytes);
            central.Write(extra);
            if (knobs.EntryComment)
                central.WriteByte((byte)'c');
        }

        var centralOffset = (uint)output.Length;
        central.Position = 0;
        central.CopyTo(output);

        var end = new byte[22];
        BinaryPrimitives.WriteUInt32LittleEndian(end, 0x06054B50);
        BinaryPrimitives.WriteUInt16LittleEndian(end.AsSpan(8), (ushort)entries.Count);
        BinaryPrimitives.WriteUInt16LittleEndian(end.AsSpan(10), (ushort)entries.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(end.AsSpan(12), (uint)central.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(end.AsSpan(16), centralOffset);
        BinaryPrimitives.WriteUInt16LittleEndian(end.AsSpan(20), (ushort)(knobs.ArchiveComment ? 1 : 0));
        output.Write(end);
        if (knobs.ArchiveComment)
            output.WriteByte((byte)'c');

        return output.ToArray();
    }

    #endregion
}
