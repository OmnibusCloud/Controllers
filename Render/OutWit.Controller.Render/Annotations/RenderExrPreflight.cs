using System.Buffers.Binary;
using System.Text;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// The checks <c>Render.FrameBatch.Annotated</c> makes on its own EXR before the reader reads it: a bounded
/// walk of the header, the offset tables and every chunk's header, held to the task. A file Blender wrote
/// for the task passes: version 2, scanline (not tiled, not deep), one part or a multipart file of at most
/// <see cref="MAX_PARTS"/> parts, every part's data and display window exactly the task's resolution, the
/// codec the render pins (ZIP), at most <see cref="MAX_CHANNELS"/> channels of unit sampling a part, the
/// chunk count the codec implies, every offset inside the file and every chunk where its part, line and
/// size say. Anything else is refused with a word (<see cref="RenderExrPreflightException"/>), without
/// allocating more than the file. Together with the reader's own limits set from the task
/// (<see cref="RenderExrIndexReader"/>), every hostile file of the test set is refused within a fraction
/// of a second and about a megabyte beyond the file.
/// </summary>
internal static class RenderExrPreflight
{
    #region Constants

    /// <summary>
    /// The most parts a file may have.
    /// </summary>
    public const int MAX_PARTS = 8;

    /// <summary>
    /// The most channels a part may have.
    /// </summary>
    public const int MAX_CHANNELS = 16;

    /// <summary>
    /// The most attributes a part's header may have.
    /// </summary>
    public const int MAX_ATTRIBUTES = 64;

    /// <summary>
    /// The largest attribute value.
    /// </summary>
    public const int MAX_ATTRIBUTE_BYTES = 64 * 1024;

    /// <summary>
    /// The largest header, all parts together; also the file's allowance beyond its pixels.
    /// </summary>
    public const int MAX_HEADER_BYTES = 1024 * 1024;

    /// <summary>
    /// All parts' channels together, per pixel: Blender writes 12 (Combined half RGBA + index float),
    /// 20 with the denoiser's Noisy Image, 28 with a Composite part.
    /// </summary>
    public const int MAX_BYTES_PER_PIXEL = 64;

    /// <summary>
    /// The codec the render pins for the frames it reads (OpenEXR's number for ZIP).
    /// </summary>
    public const int ZIP = 3;

    private const int MAGIC = 20000630;

    private const uint FLAG_LONG_NAMES = 0x400;

    private const uint FLAG_MULTIPART = 0x1000;

    private const int SHORT_NAME = 31;

    private const int LONG_NAME = 255;

    #endregion

    #region Functions

    /// <summary>
    /// The largest file a task of this resolution may read: its pixels at <see cref="MAX_BYTES_PER_PIXEL"/>
    /// plus <see cref="MAX_HEADER_BYTES"/>.
    /// </summary>
    /// <param name="width">The task's width.</param>
    /// <param name="height">The task's height.</param>
    /// <returns>The bytes.</returns>
    public static long MaxFileBytes(int width, int height) => (long)width * height * MAX_BYTES_PER_PIXEL + MAX_HEADER_BYTES;

    /// <summary>
    /// The most pixel bytes all parts together may decode to.
    /// </summary>
    /// <param name="width">The task's width.</param>
    /// <param name="height">The task's height.</param>
    /// <returns>The bytes.</returns>
    public static long MaxMaterializedBytes(int width, int height) => (long)width * height * MAX_BYTES_PER_PIXEL;

    /// <summary>
    /// Checks a whole file against the task's resolution.
    /// </summary>
    /// <param name="file">The file's bytes.</param>
    /// <param name="width">The task's width.</param>
    /// <param name="height">The task's height.</param>
    /// <param name="codec">The one codec every part must have; null takes any codec the reader knows.</param>
    /// <returns>The parts found.</returns>
    /// <exception cref="RenderExrPreflightException">The file is refused; the word says why.</exception>
    public static IReadOnlyList<RenderExrPreflightPart> Check(ReadOnlySpan<byte> file, int width, int height, int? codec = ZIP)
    {
        if (width <= 0 || height <= 0)
            throw Fail("window", $"a {width}x{height} task");
        if (file.Length < 8 || file.Length > MaxFileBytes(width, height))
            throw Fail("file_size", $"{file.Length} bytes");
        if (BinaryPrimitives.ReadInt32LittleEndian(file) != MAGIC)
            throw Fail("magic", "not an EXR");
        var version = BinaryPrimitives.ReadUInt32LittleEndian(file[4..]);
        if ((version & 0xFF) != 2)
            throw Fail("version", $"version {version & 0xFF}");
        var flags = version & ~0xFFu;
        if ((flags & ~(FLAG_LONG_NAMES | FLAG_MULTIPART)) != 0)
            throw Fail("version", $"flags 0x{flags:X}");
        var multipart = (flags & FLAG_MULTIPART) != 0;
        var maxName = (flags & FLAG_LONG_NAMES) != 0 ? LONG_NAME : SHORT_NAME;

        var position = 8;
        var parts = new List<RenderExrPreflightPart>();
        while (true)
        {
            if (position >= file.Length)
                throw Fail("header", "the file ends in its header");
            if (multipart && parts.Count > 0 && file[position] == 0)
            {
                position++;
                break;
            }
            parts.Add(ReadHeader(file, ref position, maxName, multipart));
            if (parts.Count > MAX_PARTS)
                throw Fail("parts", $"more than {MAX_PARTS}");
            if (position > MAX_HEADER_BYTES)
                throw Fail("header", "longer than the limit");
            if (!multipart)
                break;
        }

        long materialized = 0;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in parts)
        {
            if (codec.HasValue && part.Compression != codec.Value)
                throw Fail("compression", $"codec {part.Compression} where {codec.Value} is pinned");
            CheckPart(part, width, height, multipart);
            if (multipart && !names.Add(part.Name!))
                throw Fail("parts", "two parts with one name");
            materialized += (long)width * height * part.BytesPerPixel;
        }
        if (materialized > MaxMaterializedBytes(width, height))
            throw Fail("pixels", $"{materialized} bytes of pixels");

        CheckChunks(file, position, parts, width, multipart);
        return parts;
    }

    #endregion

    #region Tools

    private static RenderExrPreflightPart ReadHeader(ReadOnlySpan<byte> file, ref int position, int maxName, bool multipart)
    {
        var part = new RenderExrPreflightPart();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var name = ReadName(file, ref position, maxName);
            if (name.Length == 0)
                break;
            if (seen.Count >= MAX_ATTRIBUTES)
                throw Fail("header", $"more than {MAX_ATTRIBUTES} attributes");
            if (!seen.Add(name))
                throw Fail("header", $"attribute {name} twice");
            var type = ReadName(file, ref position, SHORT_NAME);
            if (position > file.Length - 4)
                throw Fail("header", "the file ends in an attribute");
            var size = BinaryPrimitives.ReadInt32LittleEndian(file[position..]);
            position += 4;
            if (size < 0 || size > MAX_ATTRIBUTE_BYTES || size > file.Length - position)
                throw Fail("header", $"attribute {name} of {size} bytes");
            var value = file.Slice(position, size);
            position += size;
            Interpret(part, name, type, value, maxName);
        }

        if (part.Channels.Count == 0 || part.Compression < 0 || part.DataWindow == null || part.DisplayWindow == null || part.LineOrder < 0)
            throw Fail("header", "a required attribute is missing");
        if (multipart && (part.Name == null || part.Type == null || part.ChunkCount == null))
            throw Fail("header", "a part without name, type or chunkCount");
        return part;
    }

    private static void Interpret(RenderExrPreflightPart part, string name, string type, ReadOnlySpan<byte> value, int maxName)
    {
        switch (name)
        {
            case "channels":
                Expect(type, "chlist", value, -1);
                part.Channels = ReadChannels(value, maxName);
                break;
            case "compression":
                Expect(type, "compression", value, 1);
                part.Compression = value[0];
                break;
            case "dataWindow":
                Expect(type, "box2i", value, 16);
                part.DataWindow = ReadBox(value);
                break;
            case "displayWindow":
                Expect(type, "box2i", value, 16);
                part.DisplayWindow = ReadBox(value);
                break;
            case "lineOrder":
                Expect(type, "lineOrder", value, 1);
                part.LineOrder = value[0];
                break;
            case "name":
                Expect(type, "string", value, -1);
                part.Name = Encoding.UTF8.GetString(value);
                break;
            case "type":
                Expect(type, "string", value, -1);
                part.Type = Encoding.UTF8.GetString(value);
                break;
            case "chunkCount":
                Expect(type, "int", value, 4);
                part.ChunkCount = BinaryPrimitives.ReadInt32LittleEndian(value);
                break;
            case "tiles":
                throw Fail("header", "tiled");
        }
    }

    private static void Expect(string type, string wanted, ReadOnlySpan<byte> value, int size)
    {
        if (type != wanted || (size >= 0 && value.Length != size))
            throw Fail("header", $"{type} of {value.Length} bytes where {wanted} is expected");
    }

    private static List<RenderExrPreflightChannel> ReadChannels(ReadOnlySpan<byte> value, int maxName)
    {
        var channels = new List<RenderExrPreflightChannel>();
        var position = 0;
        while (true)
        {
            var name = ReadName(value, ref position, maxName);
            if (name.Length == 0)
                break;
            if (channels.Count >= MAX_CHANNELS)
                throw Fail("channels", $"more than {MAX_CHANNELS}");
            if (position > value.Length - 16)
                throw Fail("channels", "the list ends in a channel");
            var pixelType = BinaryPrimitives.ReadInt32LittleEndian(value[position..]);
            var xSampling = BinaryPrimitives.ReadInt32LittleEndian(value[(position + 8)..]);
            var ySampling = BinaryPrimitives.ReadInt32LittleEndian(value[(position + 12)..]);
            position += 16;
            if (pixelType is < 0 or > 2)
                throw Fail("channels", $"pixel type {pixelType}");
            if (xSampling != 1 || ySampling != 1)
                throw Fail("channels", $"sampling {xSampling}x{ySampling}");
            if (channels.Any(me => me.Name == name))
                throw Fail("channels", $"{name} twice");
            channels.Add(new RenderExrPreflightChannel(name, pixelType == 1 ? 2 : 4));
        }
        if (position != value.Length)
            throw Fail("channels", "bytes after the list");
        return channels;
    }

    private static void CheckPart(RenderExrPreflightPart part, int width, int height, bool multipart)
    {
        var expected = (0, 0, width - 1, height - 1);
        if (part.DataWindow != expected)
            throw Fail(RenderExrPreflightException.WINDOW, $"data window {part.DataWindow} for a {width}x{height} task");
        if (part.DisplayWindow != expected)
            throw Fail(RenderExrPreflightException.WINDOW, $"display window {part.DisplayWindow} for a {width}x{height} task");
        if (part.LineOrder != 0)
            throw Fail("header", $"line order {part.LineOrder}");
        var lines = LinesPerChunk(part.Compression);
        part.Lines = lines;
        part.Chunks = (height + lines - 1) / lines;
        if (multipart)
        {
            if (part.Type != "scanlineimage")
                throw Fail("parts", $"part type {part.Type}");
            if (part.ChunkCount != part.Chunks)
                throw Fail("chunk_count", $"{part.ChunkCount} chunks where {part.Chunks} are expected");
        }
    }

    private static int LinesPerChunk(int compression)
    {
        return compression switch
        {
            0 or 1 or 2 => 1,
            3 or 5 => 16,
            4 => 32,
            _ => throw Fail("compression", $"codec {compression}")
        };
    }

    private static void CheckChunks(ReadOnlySpan<byte> file, int tables, List<RenderExrPreflightPart> parts, int width, bool multipart)
    {
        var total = parts.Sum(me => (long)me.Chunks);
        var tablesEnd = tables + 8 * total;
        if (tablesEnd > file.Length)
            throw Fail("offsets", "the file ends in its offset tables");
        var chunkHeader = multipart ? 12 : 8;
        var seen = new HashSet<ulong>();
        var entry = tables;
        for (var number = 0; number < parts.Count; number++)
        {
            var part = parts[number];
            var maxChunkBytes = (long)part.Lines * width * part.BytesPerPixel;
            for (var chunk = 0; chunk < part.Chunks; chunk++, entry += 8)
            {
                var offset = BinaryPrimitives.ReadUInt64LittleEndian(file[entry..]);
                if (offset < (ulong)tablesEnd || offset > (ulong)(file.Length - chunkHeader))
                    throw Fail("offsets", $"part {number} chunk {chunk} at {offset}");
                if (!seen.Add(offset))
                    throw Fail("offsets", $"two chunks at {offset}");
                var at = (int)offset;
                if (multipart && BinaryPrimitives.ReadInt32LittleEndian(file[at..]) != number)
                    throw Fail("chunk", $"part {number} chunk {chunk} names another part");
                var y = BinaryPrimitives.ReadInt32LittleEndian(file[(at + chunkHeader - 8)..]);
                if (y != chunk * part.Lines)
                    throw Fail("chunk", $"part {number} chunk {chunk} says line {y}");
                var size = BinaryPrimitives.ReadInt32LittleEndian(file[(at + chunkHeader - 4)..]);
                if (size <= 0 || size > maxChunkBytes || size > file.Length - at - chunkHeader)
                    throw Fail("chunk", $"part {number} chunk {chunk} of {size} bytes");
            }
        }
    }

    private static string ReadName(ReadOnlySpan<byte> data, ref int position, int maxName)
    {
        var limit = Math.Min(data.Length - position, maxName + 1);
        if (limit <= 0)
            throw Fail("header", "the data ends where a name is expected");
        var end = data.Slice(position, limit).IndexOf((byte)0);
        if (end < 0)
            throw Fail("header", "a name without its end");
        var name = Encoding.UTF8.GetString(data.Slice(position, end));
        position += end + 1;
        return name;
    }

    private static (int, int, int, int) ReadBox(ReadOnlySpan<byte> value)
    {
        return (BinaryPrimitives.ReadInt32LittleEndian(value),
            BinaryPrimitives.ReadInt32LittleEndian(value[4..]),
            BinaryPrimitives.ReadInt32LittleEndian(value[8..]),
            BinaryPrimitives.ReadInt32LittleEndian(value[12..]));
    }

    private static RenderExrPreflightException Fail(string word, string detail) => new(word, detail);

    #endregion
}
