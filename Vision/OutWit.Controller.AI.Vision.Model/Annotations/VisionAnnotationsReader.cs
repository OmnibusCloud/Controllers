using System.Text.Json;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// Reads a <c>render-annotations/1</c> blob as Render documents it, and takes nothing looser: JSON
/// lines, one a frame, each ended by a line feed, at most 1 MiB a row and 64 MiB a blob; a row's keys
/// in the format's order, once each; its words Render's; every object's box and pixel count those of
/// its own mask; the background and the objects covering the frame; its label digest the one its
/// labels give (<see cref="VisionRowCheck"/>). A row that breaks a rule is refused with the word of the
/// first rule it breaks (<see cref="VisionAnnotationsWords"/>), never repaired: the rows are a node's
/// word, and a row Render does not write is no row of an honest node.
/// </summary>
public static class VisionAnnotationsReader
{
    #region Constants

    /// <summary>The format's name, in every row.</summary>
    public const string SCHEMA = "render-annotations/1";

    /// <summary>The largest row, its line feed included: 1 MiB.</summary>
    public const int MAX_ROW_BYTES = 1024 * 1024;

    /// <summary>The largest blob: 64 MiB.</summary>
    public const long MAX_BLOB_BYTES = 64L * 1024 * 1024;

    /// <summary>The most objects a row may have.</summary>
    public const int MAX_OBJECTS = 4096;

    /// <summary>The largest object index value (Blender's <c>pass_index</c>); 0 is the background.</summary>
    public const int MAX_VALUE = 32767;

    /// <summary>A row's keys, in their order.</summary>
    public static readonly IReadOnlyList<string> ROW_KEYS =
    [
        "schema", "frame", "width", "height", "status", "layer", "image", "image_sha256", "index", "objects", "label_digest"
    ];

    /// <summary>The index's keys, in their order.</summary>
    public static readonly IReadOnlyList<string> INDEX_KEYS = ["integral", "values", "background_pixels"];

    /// <summary>An object's keys, in their order.</summary>
    public static readonly IReadOnlyList<string> OBJECT_KEYS = ["pass_index", "pixels", "box", "rle"];

    private static readonly JsonDocumentOptions JSON = new() { MaxDepth = 8, AllowTrailingCommas = false, CommentHandling = JsonCommentHandling.Disallow };

    #endregion

    #region Functions

    /// <summary>
    /// Reads a blob: every row, or the first refusal.
    /// </summary>
    /// <param name="blob">The blob's bytes.</param>
    /// <returns>The rows in the blob's order, or the word of the first rule broken and its line.</returns>
    public static VisionBlobReading ReadBlob(ReadOnlySpan<byte> blob)
    {
        if (blob.Length > MAX_BLOB_BYTES)
            return Refused(VisionAnnotationsWords.BLOB_TOO_LARGE, 0);
        if (blob.Length > 0 && blob[^1] != (byte)'\n')
            return Refused(VisionAnnotationsWords.LINE_FEED, 0);

        var rows = new List<VisionAnnotationRow>();
        var line = 0;
        while (blob.Length > 0)
        {
            var end = blob.IndexOf((byte)'\n');
            line++;
            var reading = ReadLine(blob[..end]);
            if (reading.Row == null)
                return Refused(reading.Word!, line);

            rows.Add(reading.Row);
            blob = blob[(end + 1)..];
        }

        return new VisionBlobReading(rows, null, 0);
    }

    /// <summary>
    /// Reads the blob of one chunk and holds it to the chunk: its rows exactly the chunk's frames, once
    /// each, in frame order, and the package digest the result claims the one its rows give.
    /// </summary>
    /// <param name="blob">The blob's bytes.</param>
    /// <param name="frames">The chunk's distinct frames, ascending.</param>
    /// <param name="claimedDigest">The package digest the result names.</param>
    /// <returns>The rows, or the word of the first rule broken and its line.</returns>
    public static VisionBlobReading ReadChunk(ReadOnlySpan<byte> blob, IReadOnlyList<int> frames, string claimedDigest)
    {
        var reading = ReadBlob(blob);
        if (!reading.Taken)
            return reading;

        if (!reading.Rows.Select(row => row.Frame).SequenceEqual(frames))
            return Refused(VisionAnnotationsWords.FRAMES, 0);

        if (!string.Equals(VisionLabelDigest.OfPackage(reading.Rows.Select(row => row.LabelDigest)), claimedDigest, StringComparison.Ordinal))
            return Refused(VisionAnnotationsWords.PACKAGE_DIGEST, 0);

        return reading;
    }

    /// <summary>
    /// Reads one line of a blob, its line feed not included.
    /// </summary>
    /// <param name="line">The line's bytes.</param>
    /// <returns>The row, or the word of the first rule it breaks.</returns>
    public static VisionRowReading ReadLine(ReadOnlySpan<byte> line)
    {
        if (line.Length + 1 > MAX_ROW_BYTES)
            return Refused(VisionAnnotationsWords.ROW_TOO_LARGE);

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(line.ToArray(), JSON);
        }
        catch (JsonException)
        {
            return Refused(VisionAnnotationsWords.NOT_JSON);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return Refused(VisionAnnotationsWords.NOT_JSON);

            return Parse(root);
        }
    }

    #endregion

    #region Tools

    private static VisionRowReading Parse(JsonElement root)
    {
        if (!HasKeys(root, ROW_KEYS))
            return Refused(VisionAnnotationsWords.KEYS);

        var index = root.GetProperty("index");
        if (index.ValueKind != JsonValueKind.Object || !HasKeys(index, INDEX_KEYS))
            return Refused(VisionAnnotationsWords.KEYS);

        var objects = root.GetProperty("objects");
        if (objects.ValueKind != JsonValueKind.Array)
            return Refused(VisionAnnotationsWords.OBJECTS);

        foreach (var item in objects.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !HasKeys(item, OBJECT_KEYS))
                return Refused(VisionAnnotationsWords.KEYS);
        }

        if (root.GetProperty("schema").ValueKind != JsonValueKind.String || root.GetProperty("schema").GetString() != SCHEMA)
            return Refused(VisionAnnotationsWords.SCHEMA);

        if (!TryInt(root.GetProperty("frame"), out var frame) || !TryInt(root.GetProperty("width"), out var width)
            || !TryInt(root.GetProperty("height"), out var height) || width <= 0 || height <= 0)
            return Refused(VisionAnnotationsWords.NUMBER);

        var status = root.GetProperty("status");
        if (status.ValueKind != JsonValueKind.String || !RenderAnnotationStatus.All.Contains(status.GetString()!))
            return Refused(VisionAnnotationsWords.STATUS);

        var area = (long)width * height;
        var integral = index.GetProperty("integral");
        if (integral.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
            || !TryValues(index.GetProperty("values"), 0, out var values)
            || !index.GetProperty("background_pixels").TryGetInt64(out var background) || background < 0 || background > area)
            return Refused(VisionAnnotationsWords.INDEX);

        var parsed = new List<VisionAnnotationObject>();
        var previous = 0;
        foreach (var item in objects.EnumerateArray())
        {
            if (!TryInt(item.GetProperty("pass_index"), out var passIndex) || passIndex <= previous || passIndex > MAX_VALUE
                || !item.GetProperty("pixels").TryGetInt64(out var pixels)
                || !TryValues(item.GetProperty("box"), int.MinValue, out var box, ordered: false) || box.Count != 4
                || item.GetProperty("rle").ValueKind != JsonValueKind.String)
                return Refused(VisionAnnotationsWords.OBJECTS);

            previous = passIndex;
            parsed.Add(new VisionAnnotationObject { PassIndex = passIndex, Pixels = pixels, Box = box, Rle = item.GetProperty("rle").GetString()! });
        }

        if (!TryText(root.GetProperty("layer"), out var layer) || !TryText(root.GetProperty("image"), out var image)
            || !TryText(root.GetProperty("image_sha256"), out var imageSha256))
            return Refused(VisionAnnotationsWords.IMAGE);

        var digest = root.GetProperty("label_digest");
        if (digest.ValueKind != JsonValueKind.String)
            return Refused(VisionAnnotationsWords.DIGEST);

        var row = new VisionAnnotationRow
        {
            Frame = frame,
            Width = width,
            Height = height,
            Status = status.GetString()!,
            Layer = layer,
            Image = image,
            ImageSha256 = imageSha256,
            Integral = integral.ValueKind == JsonValueKind.True,
            Values = values,
            BackgroundPixels = background,
            Objects = parsed,
            LabelDigest = digest.GetString()!
        };

        var word = VisionRowCheck.Check(row);
        return word == null ? new VisionRowReading(row, null) : Refused(word);
    }

    /// <summary>
    /// Whether an object's keys are exactly these, in this order, once each.
    /// </summary>
    private static bool HasKeys(JsonElement element, IReadOnlyList<string> keys)
    {
        var index = 0;
        foreach (var property in element.EnumerateObject())
        {
            if (index >= keys.Count || !string.Equals(property.Name, keys[index], StringComparison.Ordinal))
                return false;
            index++;
        }

        return index == keys.Count;
    }

    private static bool TryInt(JsonElement element, out int value)
    {
        value = 0;
        return element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value);
    }

    /// <summary>
    /// A list of integers; ascending, distinct and in least..32,767 when ordered.
    /// </summary>
    private static bool TryValues(JsonElement element, int least, out List<int> values, bool ordered = true)
    {
        values = [];
        if (element.ValueKind != JsonValueKind.Array)
            return false;

        foreach (var item in element.EnumerateArray())
        {
            if (!TryInt(item, out var value))
                return false;
            if (ordered && (value < least || value > MAX_VALUE || (values.Count > 0 && value <= values[^1])))
                return false;

            values.Add(value);
        }

        return true;
    }

    private static bool TryText(JsonElement element, out string? text)
    {
        text = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
        return element.ValueKind is JsonValueKind.String or JsonValueKind.Null;
    }

    private static VisionRowReading Refused(string word)
    {
        return new VisionRowReading(null, word);
    }

    private static VisionBlobReading Refused(string word, int line)
    {
        return new VisionBlobReading([], word, line);
    }

    #endregion
}
