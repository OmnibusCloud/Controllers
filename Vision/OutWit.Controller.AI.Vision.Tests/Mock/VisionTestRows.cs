using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OutWit.Controller.AI.Vision.Model.Annotations;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// Rows of <c>render-annotations/1</c> as Render writes them, made in the tests: from an object index
/// (each object's mask encoded column-major as pycocotools writes it, its pixels and box from its runs,
/// the row's digest by <see cref="VisionLabelDigest"/>), for each status, and as the line Render writes
/// (its keys in order, compact, a line feed after it).
/// </summary>
internal static class VisionTestRows
{
    #region Functions

    /// <summary>
    /// An <c>ok</c> row of an object index.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="labels">The index, row-major from the top, width × height values; 0 the background.</param>
    /// <param name="image">The image's SHA-256; a digest of the frame when null.</param>
    /// <returns>The row.</returns>
    public static VisionAnnotationRow Ok(int frame, int width, int height, int[] labels, string? image = null)
    {
        var objects = new List<VisionAnnotationObject>();
        foreach (var value in labels.Where(label => label != 0).Distinct().Order())
        {
            var mask = new bool[labels.Length];
            for (var x = 0; x < width; x++)
            {
                for (var y = 0; y < height; y++)
                    mask[x * height + y] = labels[y * width + x] == value;
            }

            var runs = VisionRle.RunsOf(mask);
            objects.Add(new VisionAnnotationObject
            {
                PassIndex = value,
                Pixels = VisionRle.PixelsOf(runs),
                Box = VisionRle.BoxOf(runs, height),
                Rle = VisionRle.Encode(runs)
            });
        }

        var background = labels.LongCount(label => label == 0);
        return WithDigest(new VisionAnnotationRow
        {
            Frame = frame,
            Width = width,
            Height = height,
            Status = RenderAnnotationStatus.OK,
            Layer = "ViewLayer",
            Image = VisionImageArchiveChecker.EntryName(frame),
            ImageSha256 = image ?? Sha256($"image-{frame}"),
            Integral = true,
            Values = [.. (background > 0 ? new[] { 0 } : []).Concat(objects.Select(item => item.PassIndex))],
            BackgroundPixels = background,
            Objects = objects
        });
    }

    /// <summary>
    /// A row that is not <c>ok</c>, with the index its status reads.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <param name="width">The width.</param>
    /// <param name="height">The height.</param>
    /// <param name="status">One of Render's statuses but <c>ok</c>.</param>
    /// <param name="labels">The index the node read, for the statuses that read one; null otherwise.</param>
    /// <returns>The row.</returns>
    public static VisionAnnotationRow Failed(int frame, int width, int height, string status, int[]? labels = null)
    {
        var background = labels?.LongCount(label => label == 0) ?? 0;
        var values = labels == null ? [] : labels.Distinct().Order().ToList();
        return WithDigest(status switch
        {
            RenderAnnotationStatus.SIZE_MISMATCH => new VisionAnnotationRow { Frame = frame, Width = width, Height = height, Status = status },
            RenderAnnotationStatus.INDEX_NOT_INTEGRAL => new VisionAnnotationRow
            {
                Frame = frame, Width = width, Height = height, Status = status, Layer = "ViewLayer", BackgroundPixels = background
            },
            RenderAnnotationStatus.INDEX_OUT_OF_RANGE => new VisionAnnotationRow
            {
                Frame = frame, Width = width, Height = height, Status = status, Layer = "ViewLayer", Integral = true, BackgroundPixels = background
            },
            _ => new VisionAnnotationRow
            {
                Frame = frame, Width = width, Height = height, Status = status, Layer = "ViewLayer", Integral = true, Values = values, BackgroundPixels = background
            }
        });
    }

    /// <summary>A row with its digest set to the one its labels give.</summary>
    /// <param name="row">The row.</param>
    /// <returns>A copy with the digest.</returns>
    public static VisionAnnotationRow WithDigest(VisionAnnotationRow row)
    {
        return new VisionAnnotationRow
        {
            Frame = row.Frame,
            Width = row.Width,
            Height = row.Height,
            Status = row.Status,
            Layer = row.Layer,
            Image = row.Image,
            ImageSha256 = row.ImageSha256,
            Integral = row.Integral,
            Values = row.Values,
            BackgroundPixels = row.BackgroundPixels,
            Objects = row.Objects,
            LabelDigest = VisionLabelDigest.OfFrame(row)
        };
    }

    /// <summary>
    /// The line Render writes for a row: its keys in order, compact, without the line feed.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>The line.</returns>
    public static string Line(VisionAnnotationRow row)
    {
        return Encoding.UTF8.GetString(VisionDocumentWriter.Write(json =>
        {
            json.WriteString("schema", VisionAnnotationsReader.SCHEMA);
            json.WriteNumber("frame", row.Frame);
            json.WriteNumber("width", row.Width);
            json.WriteNumber("height", row.Height);
            json.WriteString("status", row.Status);
            WriteText(json, "layer", row.Layer);
            WriteText(json, "image", row.Image);
            WriteText(json, "image_sha256", row.ImageSha256);
            json.WriteStartObject("index");
            json.WriteBoolean("integral", row.Integral);
            json.WriteStartArray("values");
            foreach (var value in row.Values)
                json.WriteNumberValue(value);
            json.WriteEndArray();
            json.WriteNumber("background_pixels", row.BackgroundPixels);
            json.WriteEndObject();
            json.WriteStartArray("objects");
            foreach (var item in row.Objects)
            {
                json.WriteStartObject();
                json.WriteNumber("pass_index", item.PassIndex);
                json.WriteNumber("pixels", item.Pixels);
                json.WriteStartArray("box");
                foreach (var value in item.Box)
                    json.WriteNumberValue(value);
                json.WriteEndArray();
                json.WriteString("rle", item.Rle);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteString("label_digest", row.LabelDigest);
        }));
    }

    /// <summary>
    /// A blob of rows: their lines, each ended by a line feed.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The blob's bytes.</returns>
    public static byte[] Blob(IEnumerable<VisionAnnotationRow> rows)
    {
        return Encoding.UTF8.GetBytes(string.Concat(rows.Select(row => Line(row) + "\n")));
    }

    /// <summary>
    /// The full row of one of Render's golden rows (which carry the labels only): the image named for its
    /// frame, a fixed image digest.
    /// </summary>
    /// <param name="golden">The golden row (<c>frame</c>, <c>width</c>, <c>height</c>, <c>index</c>, <c>objects</c>, <c>status</c>, <c>label_digest</c>).</param>
    /// <returns>The row's line.</returns>
    public static string LineOfGolden(JsonElement golden)
    {
        var frame = golden.GetProperty("frame").GetInt32();
        var status = golden.GetProperty("status").GetString()!;
        var ok = status == RenderAnnotationStatus.OK;
        var index = golden.GetProperty("index");
        var row = new VisionAnnotationRow
        {
            Frame = frame,
            Width = golden.GetProperty("width").GetInt32(),
            Height = golden.GetProperty("height").GetInt32(),
            Status = status,
            Layer = status == RenderAnnotationStatus.SIZE_MISMATCH ? null : "ViewLayer",
            Image = ok ? VisionImageArchiveChecker.EntryName(frame) : null,
            ImageSha256 = ok ? Sha256($"golden-{frame}") : null,
            Integral = index.GetProperty("integral").GetBoolean(),
            Values = [.. index.GetProperty("values").EnumerateArray().Select(value => value.GetInt32())],
            BackgroundPixels = index.GetProperty("background_pixels").GetInt64(),
            Objects = [.. golden.GetProperty("objects").EnumerateArray().Select(item => new VisionAnnotationObject
            {
                PassIndex = item.GetProperty("pass_index").GetInt32(),
                Pixels = item.GetProperty("pixels").GetInt64(),
                Box = [.. item.GetProperty("box").EnumerateArray().Select(value => value.GetInt32())],
                Rle = item.GetProperty("rle").GetString()!
            })],
            LabelDigest = golden.GetProperty("label_digest").GetString()!
        };
        return Line(row);
    }

    /// <summary>The SHA-256 of a text, lowercase hex.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The digest.</returns>
    public static string Sha256(string text)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    #endregion

    #region Tools

    private static void WriteText(Utf8JsonWriter json, string name, string? text)
    {
        if (text == null)
            json.WriteNull(name);
        else
            json.WriteString(name, text);
    }

    #endregion
}
