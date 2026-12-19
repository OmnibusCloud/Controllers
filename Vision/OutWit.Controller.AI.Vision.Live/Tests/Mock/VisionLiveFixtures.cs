using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Writing;

namespace OutWit.Controller.AI.Vision.Live.Tests.Mock;

/// <summary>
/// The tests' runs: a golden run of the Vision controller's tests copied into a folder of the test's own, and, when
/// asked, an images archive a shard written here as Render writes it (stored entries named by frame at 1980-01-01 00:00,
/// 8-bit RGB PNGs of the run's resolution with IHDR, IDAT and IEND only) for every image its COCO file lists, with
/// <c>dataset.json</c> and the report told the archives' sizes and digests, as a real run's would be.
/// </summary>
internal static class VisionLiveFixtures
{
    #region Constants

    /// <summary>The golden runs.</summary>
    public static readonly IReadOnlyList<string> GOLDEN = ["clean", "dispute-no-majority", "dispute-resolved", "refusals", "structural", "unbound"];

    private static readonly JsonSerializerOptions COMPACT = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private const ushort DOS_DATE = (0 << 9) | (1 << 5) | 1;

    #endregion

    #region Functions

    /// <summary>
    /// Copies a golden run into a new folder.
    /// </summary>
    /// <param name="name">The golden run.</param>
    /// <param name="archives">Whether every shard gets an archive written here.</param>
    /// <returns>The folder.</returns>
    public static string Run(string name, bool archives = false)
    {
        var source = Path.Combine(TestContext.CurrentContext.TestDirectory, "Golden", name);
        var folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "runs", $"{name}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));

        if (archives)
            WriteArchives(folder, _ => (null, false, false));

        return folder;
    }

    /// <summary>
    /// Writes every shard's archive, each from its COCO file's images, and tells <c>dataset.json</c> and the report.
    /// </summary>
    /// <param name="folder">The run's folder.</param>
    /// <param name="change">What a shard's archive carries that Render's would not: an extra PNG chunk (its type), a time
    /// on its entries, an extra field on its entries.</param>
    public static void WriteArchives(string folder, Func<int, (string? Chunk, bool Time, bool Extra)> change)
    {
        var dataset = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, VisionDocumentWords.DATASET_FILE)))!.AsObject();
        var provenance = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, VisionDocumentWords.PROVENANCE_FILE)))!;
        var width = provenance["render_options"]!["resolutionX"]!.GetValue<int>();
        var height = provenance["render_options"]!["resolutionY"]!.GetValue<int>();
        var shards = dataset["shards"]!.AsArray();
        var sizes = new List<long>();
        for (var index = 0; index < shards.Count; index++)
        {
            var shard = shards[index]!.AsObject();
            var coco = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, shard["annotations_file"]!.GetValue<string>())))!;
            var frames = coco["images"]!.AsArray().Select(image => image!["id"]!.GetValue<int>()).ToList();
            var (chunk, time, extra) = change(index);
            var bytes = Archive(frames, width, height, chunk, time, extra);
            File.WriteAllBytes(Path.Combine(folder, shard["images_file"]!.GetValue<string>()), bytes);
            shard["images_sha256"] = Convert.ToHexStringLower(SHA256.HashData(bytes));
            shard["images_bytes"] = bytes.LongLength;
            sizes.Add(bytes.LongLength);
        }

        File.WriteAllText(Path.Combine(folder, VisionDocumentWords.DATASET_FILE), dataset.ToJsonString(COMPACT));
        var report = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, VisionDocumentWords.REPORT_FILE)))!.AsObject();
        sizes.Sort();
        var imageBytes = report["shards"]!["image_bytes"]!.AsObject();
        imageBytes["min"] = sizes[0];
        imageBytes["median"] = VisionDocuments.NearestRank(sizes, 0.5);
        imageBytes["max"] = sizes[^1];
        File.WriteAllText(Path.Combine(folder, VisionDocumentWords.REPORT_FILE), report.ToJsonString(COMPACT));
    }

    /// <summary>
    /// Changes a document of a folder: parsed, changed, written back compactly.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="file">The document's file.</param>
    /// <param name="change">The change.</param>
    public static void Change(string folder, string file, Action<JsonNode> change)
    {
        var path = Path.Combine(folder, file);
        var node = JsonNode.Parse(File.ReadAllText(path))!;
        change(node);
        File.WriteAllText(path, node.ToJsonString(COMPACT));
    }

    /// <summary>
    /// Changes the lines of <c>samples.jsonl</c>.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="change">The change, given the lines.</param>
    public static void ChangeSamples(string folder, Func<List<string>, List<string>> change)
    {
        var path = Path.Combine(folder, VisionDocumentWords.SAMPLES_FILE);
        var lines = File.ReadAllText(path).Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
        File.WriteAllText(path, string.Join("", change(lines).Select(line => line + "\n")));
    }

    /// <summary>
    /// A stored archive of PNGs, one a frame, as Render writes it, but for what is asked to differ.
    /// </summary>
    /// <param name="frames">The frames, ascending.</param>
    /// <param name="width">The images' width.</param>
    /// <param name="height">The images' height.</param>
    /// <param name="chunk">A chunk to add to every PNG before IEND (its type, with a text); null for none.</param>
    /// <param name="time">Whether the entries carry a time of their own.</param>
    /// <param name="extra">Whether the entries carry an extra field.</param>
    /// <returns>The archive's bytes.</returns>
    public static byte[] Archive(IReadOnlyList<int> frames, int width, int height, string? chunk = null, bool time = false, bool extra = false)
    {
        using var output = new MemoryStream();
        var central = new MemoryStream();
        var date = time ? (ushort)((46 << 9) | (12 << 5) | 11) : DOS_DATE;
        var clock = time ? (ushort)((13 << 11) | (42 << 5)) : (ushort)0;
        var extraField = extra ? new byte[] { 0x55, 0x54, 0x05, 0x00, 0x01, 0x10, 0x20, 0x30, 0x40 } : [];
        foreach (var frame in frames)
        {
            var name = Encoding.ASCII.GetBytes(VisionImageArchiveChecker.EntryName(frame));
            var png = Png(width, height, frame, chunk);
            var crc = VisionCrc32.Compute(png);
            var offset = (uint)output.Position;
            Header(output, 0x04034B50, local: true, clock, date, crc, (uint)png.Length, name, extraField, 0);
            output.Write(png);
            Header(central, 0x02014B50, local: false, clock, date, crc, (uint)png.Length, name, extraField, offset);
        }

        var centralOffset = (uint)output.Position;
        central.Position = 0;
        central.CopyTo(output);
        var end = new byte[22];
        BinaryPrimitives.WriteUInt32LittleEndian(end, 0x06054B50);
        BinaryPrimitives.WriteUInt16LittleEndian(end.AsSpan(8), (ushort)frames.Count);
        BinaryPrimitives.WriteUInt16LittleEndian(end.AsSpan(10), (ushort)frames.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(end.AsSpan(12), (uint)central.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(end.AsSpan(16), centralOffset);
        output.Write(end);
        return output.ToArray();
    }

    /// <summary>An 8-bit RGB PNG of a size, its pixels from the frame, with IHDR, IDAT and IEND, and a chunk asked for.</summary>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <param name="frame">The frame its pixels come from.</param>
    /// <param name="chunk">A chunk's type to add with a text; null for none.</param>
    /// <returns>The PNG.</returns>
    public static byte[] Png(int width, int height, int frame, string? chunk = null)
    {
        using var output = new MemoryStream();
        output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;
        header[9] = 2;
        Chunk(output, "IHDR", header);
        using var raw = new MemoryStream();
        using (var zlib = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
        {
            for (var y = 0; y < height; y++)
            {
                zlib.WriteByte(0);
                for (var x = 0; x < width; x++)
                {
                    zlib.WriteByte((byte)(x * 7 + frame));
                    zlib.WriteByte((byte)(y * 5));
                    zlib.WriteByte((byte)frame);
                }
            }
        }

        Chunk(output, "IDAT", raw.ToArray());
        if (chunk != null)
            Chunk(output, chunk, Encoding.Latin1.GetBytes("Comment\0rendered at 13:42 on a workstation"));
        Chunk(output, "IEND", []);
        return output.ToArray();
    }

    #endregion

    #region Tools

    private static void Header(Stream output, uint signature, bool local, ushort clock, ushort date, uint crc, uint size, byte[] name, byte[] extra, uint offset)
    {
        var header = new byte[local ? 30 : 46];
        BinaryPrimitives.WriteUInt32LittleEndian(header, signature);
        var at = 4;
        if (!local)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(at), 20);
            at += 2;
        }

        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(at), 10);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(at + 6), clock);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(at + 8), date);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(at + 10), crc);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(at + 14), size);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(at + 18), size);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(at + 22), (ushort)name.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(at + 24), (ushort)extra.Length);
        if (!local)
            BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(42), offset);
        output.Write(header);
        output.Write(name);
        output.Write(extra);
    }

    private static void Chunk(Stream output, string type, byte[] data)
    {
        var length = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        output.Write(length);
        var typed = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
        output.Write(typed);
        var crc = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crc, VisionCrc32.Compute(typed));
        output.Write(crc);
    }

    #endregion
}
