using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// Holds the images archive of a chunk to its format, as <c>Render.FrameBatch.Annotated</c> writes it on the node: a zip of
/// stored entries named <c>images/frame_&lt;frame, 9 digits&gt;.png</c>, exactly the images of the
/// chunk's <c>ok</c> rows in frame order; every entry's time 1980-01-01 00:00; no extra fields, no
/// comments, no data descriptors, no 64-bit extensions; each entry's bytes the CRC-32 its headers name
/// and the SHA-256 its row names; each PNG 8-bit RGB of the task's size with only the chunks Render
/// keeps (<see cref="VisionPngChunks"/>); at most 256 MiB. It reads the end record, the central
/// directory, each local header and each PNG's chunk headers; it never decodes an image.
/// </summary>
public static class VisionImageArchiveChecker
{
    #region Constants

    /// <summary>The largest archive: 256 MiB.</summary>
    public const long MAX_BYTES = 256L * 1024 * 1024;

    /// <summary>The folder of the entries.</summary>
    public const string ENTRY_FOLDER = "images/";

    private const uint LOCAL_HEADER = 0x04034B50;

    private const uint CENTRAL_HEADER = 0x02014B50;

    private const uint END_OF_CENTRAL_DIRECTORY = 0x06054B50;

    private const ushort VERSION_MADE_BY = 20;

    private const ushort VERSION_NEEDED = 10;

    // 1980-01-01 00:00: (year - 1980) << 9 | month << 5 | day, and a time of 0.
    private const ushort DOS_DATE = (0 << 9) | (1 << 5) | 1;

    private const int LOCAL_HEADER_BYTES = 30;

    private const int CENTRAL_HEADER_BYTES = 46;

    private const int END_BYTES = 22;

    #endregion

    #region Functions

    /// <summary>
    /// The entry name of a frame's image: <c>images/frame_&lt;frame, 9 digits&gt;.png</c>.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <returns>The name.</returns>
    public static string EntryName(int frame)
    {
        return ENTRY_FOLDER + "frame_" + frame.ToString("D9", CultureInfo.InvariantCulture) + ".png";
    }

    /// <summary>
    /// Holds an archive to the rows of its chunk.
    /// </summary>
    /// <param name="archive">The archive: a stream that can seek, read from its start.</param>
    /// <param name="rows">The chunk's rows, taken by <see cref="VisionAnnotationsReader"/>; their <c>ok</c> rows name the entries.</param>
    /// <returns>Nothing, or the first rule the archive breaks.</returns>
    public static VisionArchiveCheck Check(Stream archive, IReadOnlyList<VisionAnnotationRow> rows)
    {
        var images = rows.Where(row => row.Status == RenderAnnotationStatus.OK).Select(row => (row.Frame, row.ImageSha256 ?? string.Empty)).ToList();
        var width = rows.Count > 0 ? rows[0].Width : 0;
        var height = rows.Count > 0 ? rows[0].Height : 0;
        return Check(archive, width, height, images);
    }

    /// <summary>
    /// Holds an archive to the images it must hold.
    /// </summary>
    /// <param name="archive">The archive: a stream that can seek, read from its start.</param>
    /// <param name="width">The task's width.</param>
    /// <param name="height">The task's height.</param>
    /// <param name="images">The frames whose images it must hold, ascending, each with its image's SHA-256.</param>
    /// <returns>Nothing, or the first rule the archive breaks.</returns>
    public static VisionArchiveCheck Check(Stream archive, int width, int height, IReadOnlyList<(int Frame, string Sha256)> images)
    {
        var length = archive.Length;
        if (length > MAX_BYTES)
            return Broken(VisionArchiveWords.TOO_LARGE, null);
        if (length < END_BYTES)
            return Broken(VisionArchiveWords.NOT_A_ZIP, null);

        var end = Read(archive, length - END_BYTES, END_BYTES);
        var total = BinaryPrimitives.ReadUInt16LittleEndian(end.AsSpan(10));
        var centralSize = BinaryPrimitives.ReadUInt32LittleEndian(end.AsSpan(12));
        var centralOffset = BinaryPrimitives.ReadUInt32LittleEndian(end.AsSpan(16));
        if (BinaryPrimitives.ReadUInt32LittleEndian(end) != END_OF_CENTRAL_DIRECTORY
            || BinaryPrimitives.ReadUInt16LittleEndian(end.AsSpan(4)) != 0 || BinaryPrimitives.ReadUInt16LittleEndian(end.AsSpan(6)) != 0
            || BinaryPrimitives.ReadUInt16LittleEndian(end.AsSpan(8)) != total || BinaryPrimitives.ReadUInt16LittleEndian(end.AsSpan(20)) != 0
            || (long)centralOffset + centralSize != length - END_BYTES)
            return Broken(VisionArchiveWords.NOT_A_ZIP, null);

        var central = Read(archive, centralOffset, (int)centralSize);
        var listed = new List<(string Name, uint Crc, uint Size, uint Offset)>(total);
        var at = 0;
        for (var i = 0; i < total; i++)
        {
            if (central.Length - at < CENTRAL_HEADER_BYTES)
                return Broken(VisionArchiveWords.CENTRAL_ENTRY, null);

            var entry = central.AsSpan(at);
            var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(entry[28..]);
            var compressed = BinaryPrimitives.ReadUInt32LittleEndian(entry[20..]);
            var uncompressed = BinaryPrimitives.ReadUInt32LittleEndian(entry[24..]);
            if (BinaryPrimitives.ReadUInt32LittleEndian(entry) != CENTRAL_HEADER
                || BinaryPrimitives.ReadUInt16LittleEndian(entry[4..]) != VERSION_MADE_BY
                || !IsFixed(entry[6..], uncompressed == compressed)
                || BinaryPrimitives.ReadUInt16LittleEndian(entry[30..]) != 0 || BinaryPrimitives.ReadUInt16LittleEndian(entry[32..]) != 0
                || BinaryPrimitives.ReadUInt16LittleEndian(entry[34..]) != 0 || BinaryPrimitives.ReadUInt16LittleEndian(entry[36..]) != 0
                || BinaryPrimitives.ReadUInt32LittleEndian(entry[38..]) != 0
                || central.Length - at - CENTRAL_HEADER_BYTES < nameLength)
                return Broken(VisionArchiveWords.CENTRAL_ENTRY, null);

            var name = entry.Slice(CENTRAL_HEADER_BYTES, nameLength);
            if (!Ascii.IsValid(name))
                return Broken(VisionArchiveWords.ENTRY_NAME, null);

            listed.Add((Encoding.ASCII.GetString(name), BinaryPrimitives.ReadUInt32LittleEndian(entry[16..]), compressed,
                BinaryPrimitives.ReadUInt32LittleEndian(entry[42..])));
            at += CENTRAL_HEADER_BYTES + nameLength;
        }

        if (at != central.Length)
            return Broken(VisionArchiveWords.CENTRAL_ENTRY, null);

        var named = new List<(string Name, int Frame)>(listed.Count);
        foreach (var (name, _, _, _) in listed)
        {
            if (!TryFrame(name, out var frame))
                return Broken(VisionArchiveWords.ENTRY_NAME, null);
            named.Add((name, frame));
        }

        if (!named.Select(item => item.Frame).SequenceEqual(images.Select(image => image.Frame)))
            return Broken(VisionArchiveWords.ENTRIES, null);

        var entries = new List<VisionArchiveEntry>(listed.Count);
        long position = 0;
        for (var i = 0; i < listed.Count; i++)
        {
            var (name, crc, size, offset) = listed[i];
            if (offset != position || position + LOCAL_HEADER_BYTES + name.Length + size > centralOffset)
                return Broken(VisionArchiveWords.LAYOUT, name);

            var local = Read(archive, offset, LOCAL_HEADER_BYTES + name.Length);
            if (BinaryPrimitives.ReadUInt32LittleEndian(local) != LOCAL_HEADER
                || !IsFixed(local.AsSpan(4), true)
                || BinaryPrimitives.ReadUInt32LittleEndian(local.AsSpan(14)) != crc
                || BinaryPrimitives.ReadUInt32LittleEndian(local.AsSpan(18)) != size || BinaryPrimitives.ReadUInt32LittleEndian(local.AsSpan(22)) != size
                || BinaryPrimitives.ReadUInt16LittleEndian(local.AsSpan(26)) != name.Length || BinaryPrimitives.ReadUInt16LittleEndian(local.AsSpan(28)) != 0
                || !local.AsSpan(LOCAL_HEADER_BYTES).SequenceEqual(Encoding.ASCII.GetBytes(name)))
                return Broken(VisionArchiveWords.LOCAL_ENTRY, name);

            var data = Read(archive, offset + LOCAL_HEADER_BYTES + name.Length, (int)size);
            if (VisionCrc32.Compute(data) != crc)
                return Broken(VisionArchiveWords.ENTRY_CRC, name);

            var sha256 = VisionLabelDigest.Hex(SHA256.HashData(data));
            if (!string.Equals(sha256, images[i].Sha256, StringComparison.Ordinal))
                return Broken(VisionArchiveWords.IMAGE_DIGEST, name);

            var word = VisionPngChunks.Check(data, width, height, out var chunks);
            if (word != null)
                return Broken(word, name);

            entries.Add(new VisionArchiveEntry(name, named[i].Frame, offset, size, sha256, chunks));
            position = offset + LOCAL_HEADER_BYTES + name.Length + size;
        }

        return position == centralOffset
            ? new VisionArchiveCheck(null, null, entries)
            : Broken(VisionArchiveWords.LAYOUT, null);
    }

    #endregion

    #region Tools

    /// <summary>
    /// The members a local header and a central entry share from "version needed" on: version 10,
    /// no flags, stored, 1980-01-01 00:00, and the sizes equal.
    /// </summary>
    private static bool IsFixed(ReadOnlySpan<byte> header, bool sizesEqual)
    {
        return BinaryPrimitives.ReadUInt16LittleEndian(header) == VERSION_NEEDED
               && BinaryPrimitives.ReadUInt16LittleEndian(header[2..]) == 0
               && BinaryPrimitives.ReadUInt16LittleEndian(header[4..]) == 0
               && BinaryPrimitives.ReadUInt16LittleEndian(header[6..]) == 0
               && BinaryPrimitives.ReadUInt16LittleEndian(header[8..]) == DOS_DATE
               && sizesEqual;
    }

    /// <summary>
    /// The frame of an entry name, when the name is the one <see cref="EntryName"/> gives it.
    /// </summary>
    private static bool TryFrame(string name, out int frame)
    {
        frame = 0;
        const string prefix = ENTRY_FOLDER + "frame_";
        if (!name.StartsWith(prefix, StringComparison.Ordinal) || !name.EndsWith(".png", StringComparison.Ordinal))
            return false;

        var digits = name[prefix.Length..^4];
        return digits.Length >= 9 && digits.All(char.IsAsciiDigit)
                                  && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out frame)
                                  && string.Equals(EntryName(frame), name, StringComparison.Ordinal);
    }

    private static byte[] Read(Stream stream, long offset, int count)
    {
        var buffer = new byte[count];
        stream.Position = offset;
        stream.ReadExactly(buffer);
        return buffer;
    }

    private static VisionArchiveCheck Broken(string word, string? entry)
    {
        return new VisionArchiveCheck(word, entry, []);
    }

    #endregion
}
