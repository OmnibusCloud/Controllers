using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace OutWit.Controller.AI.Vision.Live.Documents;

/// <summary>
/// Reads an images archive by its headers, from a file stream that seeks: the end record (found even behind a comment),
/// the central directory, each entry's local header, and a PNG entry's chunk headers. It never reads an image's data
/// unless asked for a chunk Render does not keep, and decodes nothing. What is malformed is said with a word, never an
/// exception: an archive from a machine is not trusted.
/// </summary>
internal static class VisionLiveZip
{
    #region Constants

    /// <summary>The chunks Render keeps in a PNG: none of them can carry a text.</summary>
    public static readonly IReadOnlySet<string> KEPT_CHUNKS = new HashSet<string>(StringComparer.Ordinal) { "IHDR", "IDAT", "IEND", "sRGB", "gAMA", "cHRM", "pHYs" };

    /// <summary>The most bytes read of one chunk's data.</summary>
    public const int MAX_CHUNK_READ = 1024 * 1024;

    private const uint LOCAL_HEADER = 0x04034B50;

    private const uint CENTRAL_HEADER = 0x02014B50;

    private const uint END_RECORD = 0x06054B50;

    private const int END_BYTES = 22;

    private const int CENTRAL_BYTES = 46;

    private const int LOCAL_BYTES = 30;

    private const int MAX_COMMENT = 65535;

    private static readonly byte[] PNG_SIGNATURE = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static readonly Regex IMAGE_NAME = new(@"^images/frame_(\d{9,})\.png$", RegexOptions.CultureInvariant);

    #endregion

    #region Functions

    /// <summary>
    /// Reads an archive's directory and every entry's local header.
    /// </summary>
    /// <param name="stream">The archive, from its start; it must seek.</param>
    /// <param name="problem">What is malformed; null when it was read.</param>
    /// <returns>The archive; null when it cannot be read.</returns>
    public static VisionLiveZipArchive? Read(Stream stream, out string? problem)
    {
        problem = null;
        var length = stream.Length;
        if (length < END_BYTES)
        {
            problem = "shorter than an end record";
            return null;
        }

        var tailLength = (int)Math.Min(length, END_BYTES + MAX_COMMENT);
        var tail = ReadAt(stream, length - tailLength, tailLength);
        var end = -1;
        for (var at = tail.Length - END_BYTES; at >= 0; at--)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(at)) == END_RECORD
                && at + END_BYTES + BinaryPrimitives.ReadUInt16LittleEndian(tail.AsSpan(at + 20)) == tail.Length)
            {
                end = at;
                break;
            }
        }

        if (end < 0)
        {
            problem = "no end record";
            return null;
        }

        var record = tail.AsSpan(end);
        var count = BinaryPrimitives.ReadUInt16LittleEndian(record[10..]);
        var centralSize = BinaryPrimitives.ReadUInt32LittleEndian(record[12..]);
        var centralOffset = BinaryPrimitives.ReadUInt32LittleEndian(record[16..]);
        var comment = record.Slice(END_BYTES, BinaryPrimitives.ReadUInt16LittleEndian(record[20..])).ToArray();
        if ((long)centralOffset + centralSize > length)
        {
            problem = "a central directory past the end";
            return null;
        }

        var central = ReadAt(stream, centralOffset, (int)centralSize);
        var entries = new List<VisionLiveZipEntry>(count);
        var position = 0;
        for (var i = 0; i < count; i++)
        {
            if (central.Length - position < CENTRAL_BYTES || BinaryPrimitives.ReadUInt32LittleEndian(central.AsSpan(position)) != CENTRAL_HEADER)
            {
                problem = "a central entry that is not one";
                return null;
            }

            var c = central.AsSpan(position);
            var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(c[28..]);
            var extraLength = BinaryPrimitives.ReadUInt16LittleEndian(c[30..]);
            var commentLength = BinaryPrimitives.ReadUInt16LittleEndian(c[32..]);
            if (central.Length - position < CENTRAL_BYTES + nameLength + extraLength + commentLength)
            {
                problem = "a central entry cut short";
                return null;
            }

            var name = Encoding.Latin1.GetString(c.Slice(CENTRAL_BYTES, nameLength));
            var extra = c.Slice(CENTRAL_BYTES + nameLength, extraLength).ToArray();
            var entryComment = c.Slice(CENTRAL_BYTES + nameLength + extraLength, commentLength).ToArray();
            var offset = BinaryPrimitives.ReadUInt32LittleEndian(c[42..]);
            if ((long)offset + LOCAL_BYTES > length)
            {
                problem = "a local header past the end";
                return null;
            }

            var local = ReadAt(stream, offset, LOCAL_BYTES);
            if (BinaryPrimitives.ReadUInt32LittleEndian(local) != LOCAL_HEADER)
            {
                problem = "a local header that is not one";
                return null;
            }

            var localNameLength = BinaryPrimitives.ReadUInt16LittleEndian(local.AsSpan(26));
            var localExtraLength = BinaryPrimitives.ReadUInt16LittleEndian(local.AsSpan(28));
            var localExtra = (long)offset + LOCAL_BYTES + localNameLength + localExtraLength <= length
                ? ReadAt(stream, offset + LOCAL_BYTES + localNameLength, localExtraLength)
                : [];
            entries.Add(new VisionLiveZipEntry(
                name,
                BinaryPrimitives.ReadUInt32LittleEndian(c[16..]),
                BinaryPrimitives.ReadUInt32LittleEndian(c[20..]),
                BinaryPrimitives.ReadUInt32LittleEndian(c[24..]),
                offset,
                BinaryPrimitives.ReadUInt16LittleEndian(c[10..]),
                BinaryPrimitives.ReadUInt16LittleEndian(c[8..]),
                BinaryPrimitives.ReadUInt16LittleEndian(c[12..]),
                BinaryPrimitives.ReadUInt16LittleEndian(c[14..]),
                extra,
                entryComment,
                BinaryPrimitives.ReadUInt32LittleEndian(c[38..]),
                BinaryPrimitives.ReadUInt16LittleEndian(local.AsSpan(10)),
                BinaryPrimitives.ReadUInt16LittleEndian(local.AsSpan(12)),
                localExtra,
                (long)offset + LOCAL_BYTES + localNameLength + localExtraLength));
            position += CENTRAL_BYTES + nameLength + extraLength + commentLength;
        }

        return new VisionLiveZipArchive(entries, comment, centralOffset);
    }

    /// <summary>
    /// Whether a name is the one Render gives a frame's image: <c>images/frame_&lt;frame, 9 digits&gt;.png</c>.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True when it is.</returns>
    public static bool IsImageName(string name)
    {
        return TryFrame(name, out _);
    }

    /// <summary>
    /// The frame an entry's name names.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="frame">The frame; 0 when the name is not Render's.</param>
    /// <returns>True when the name is Render's.</returns>
    public static bool TryFrame(string name, out int frame)
    {
        frame = 0;
        var match = IMAGE_NAME.Match(name);
        return match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out frame)
                             && string.Equals(name, $"images/frame_{frame:D9}.png", StringComparison.Ordinal);
    }

    /// <summary>
    /// The chunks of a PNG entry, read by their headers: the data of a chunk Render keeps is skipped, the data of any
    /// other is read (at most <see cref="MAX_CHUNK_READ"/> bytes). Stops at IEND, at the entry's end, or at a header that
    /// cannot be one; nothing at all when the entry is no PNG.
    /// </summary>
    /// <param name="stream">The archive.</param>
    /// <param name="entry">The entry.</param>
    /// <returns>The chunks in order.</returns>
    public static IEnumerable<VisionLivePngChunk> Chunks(Stream stream, VisionLiveZipEntry entry)
    {
        var end = entry.DataOffset + entry.CompressedSize;
        if (entry.Method != 0 || end > stream.Length || entry.CompressedSize < PNG_SIGNATURE.Length
            || !ReadAt(stream, entry.DataOffset, PNG_SIGNATURE.Length).AsSpan().SequenceEqual(PNG_SIGNATURE))
            yield break;

        var at = entry.DataOffset + PNG_SIGNATURE.Length;
        while (at + 12 <= end)
        {
            var header = ReadAt(stream, at, 8);
            var length = BinaryPrimitives.ReadUInt32BigEndian(header);
            var type = Encoding.Latin1.GetString(header, 4, 4);
            if (at + 12 + length > end)
                yield break;

            var data = KEPT_CHUNKS.Contains(type) ? [] : ReadAt(stream, at + 8, (int)Math.Min(length, MAX_CHUNK_READ));
            yield return new VisionLivePngChunk(type, length, data);
            if (type == "IEND")
                yield break;

            at += 12 + length;
        }
    }

    /// <summary>
    /// The header of a PNG entry: its signature and IHDR, from the first 33 bytes.
    /// </summary>
    /// <param name="stream">The archive.</param>
    /// <param name="entry">The entry.</param>
    /// <returns>Width, height, bit depth, colour type and interlace; null when the entry does not start as a PNG does.</returns>
    public static (int Width, int Height, int Depth, int Colour, int Interlace)? Header(Stream stream, VisionLiveZipEntry entry)
    {
        if (entry.CompressedSize < 33 || entry.DataOffset + 33 > stream.Length)
            return null;

        var head = ReadAt(stream, entry.DataOffset, 33);
        if (!head.AsSpan(0, 8).SequenceEqual(PNG_SIGNATURE) || BinaryPrimitives.ReadUInt32BigEndian(head.AsSpan(8)) != 13
            || Encoding.Latin1.GetString(head, 12, 4) != "IHDR")
            return null;

        return ((int)BinaryPrimitives.ReadUInt32BigEndian(head.AsSpan(16)), (int)BinaryPrimitives.ReadUInt32BigEndian(head.AsSpan(20)), head[24], head[25], head[28]);
    }

    /// <summary>
    /// The bytes of an entry.
    /// </summary>
    /// <param name="stream">The archive.</param>
    /// <param name="entry">The entry.</param>
    /// <returns>Its stored bytes.</returns>
    public static byte[] Data(Stream stream, VisionLiveZipEntry entry)
    {
        return ReadAt(stream, entry.DataOffset, (int)entry.CompressedSize);
    }

    #endregion

    #region Tools

    private static byte[] ReadAt(Stream stream, long offset, int count)
    {
        var buffer = new byte[count];
        stream.Position = offset;
        stream.ReadExactly(buffer);
        return buffer;
    }

    #endregion
}
