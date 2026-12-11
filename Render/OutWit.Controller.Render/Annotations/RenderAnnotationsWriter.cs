using System.Text.Encodings.Web;
using System.Text.Json;
using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// Writes a <c>render-annotations/1</c> blob as it goes: JSON lines, one a frame, each ended by a line feed,
/// in the order the rows come (frame order), and keeps the package's label digest
/// (<see cref="RenderLabelDigest"/>). A row is
/// <code>{"schema":"render-annotations/1","frame":F,"width":W,"height":H,"status":S,"layer":L,"image":I,"image_sha256":D,
///  "index":{"integral":B,"values":[...],"background_pixels":N},
///  "objects":[{"pass_index":P,"pixels":N,"box":[X,Y,W,H],"rle":"..."}],"label_digest":G}</code>
/// with the keys in that order and no whitespace. A row over <see cref="MAX_ROW_BYTES"/> is written as
/// <see cref="RenderAnnotationStatus.LABELS_TOO_LARGE"/> instead (<see cref="Limit"/>); a blob over
/// <see cref="MAX_BLOB_BYTES"/> is refused (<see cref="RenderAnnotatedFault.ANNOTATIONS_TOO_LARGE"/>).
/// </summary>
internal sealed class RenderAnnotationsWriter
{
    #region Constants

    /// <summary>
    /// The format's name, in every row.
    /// </summary>
    public const string SCHEMA = "render-annotations/1";

    /// <summary>
    /// The largest row, its line feed included: 1 MiB.
    /// </summary>
    public const int MAX_ROW_BYTES = 1024 * 1024;

    /// <summary>
    /// The largest blob: 64 MiB.
    /// </summary>
    public const long MAX_BLOB_BYTES = 64L * 1024 * 1024;

    /// <summary>
    /// The most objects a row may have.
    /// </summary>
    public const int MAX_OBJECTS = 4096;

    private static readonly JsonWriterOptions JSON_OPTIONS = new()
    {
        Indented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    #endregion

    #region Fields

    private readonly Stream m_output;

    private readonly long m_maxBytes;

    private readonly List<string> m_digests = [];

    private long m_written;

    #endregion

    #region Constructors

    /// <summary>
    /// Starts a blob.
    /// </summary>
    /// <param name="output">Where it is written, from its first byte.</param>
    /// <param name="maxBytes">The largest blob; <see cref="MAX_BLOB_BYTES"/> unless a test asks for less.</param>
    public RenderAnnotationsWriter(Stream output, long maxBytes = MAX_BLOB_BYTES)
    {
        m_output = output;
        m_maxBytes = Math.Min(maxBytes, MAX_BLOB_BYTES);
    }

    #endregion

    #region Functions

    /// <summary>
    /// The row as it is written, its limits applied: a row whose objects are over <see cref="MAX_OBJECTS"/>
    /// or whose line is over <see cref="MAX_ROW_BYTES"/> becomes <see cref="RenderAnnotationStatus.LABELS_TOO_LARGE"/>,
    /// with no objects and no image.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>The row to write, and its line (with the line feed).</returns>
    public static (RenderAnnotationRow Row, byte[] Line) Limit(RenderAnnotationRow row)
    {
        if (row.Objects.Count <= MAX_OBJECTS)
        {
            var line = Serialize(row);
            if (line.Length <= MAX_ROW_BYTES)
                return (row, line);
        }

        var limited = new RenderAnnotationRow
        {
            Frame = row.Frame,
            Width = row.Width,
            Height = row.Height,
            Status = RenderAnnotationStatus.LABELS_TOO_LARGE,
            Layer = row.Layer,
            Integral = row.Integral,
            Values = row.Values,
            BackgroundPixels = row.BackgroundPixels
        };
        return (limited, Serialize(limited));
    }

    /// <summary>
    /// One row as a line: its JSON and a line feed, with its label digest.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>The UTF-8 bytes.</returns>
    public static byte[] Serialize(RenderAnnotationRow row)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, JSON_OPTIONS))
        {
            json.WriteStartObject();
            json.WriteString("schema", SCHEMA);
            json.WriteNumber("frame", row.Frame);
            json.WriteNumber("width", row.Width);
            json.WriteNumber("height", row.Height);
            json.WriteString("status", row.Status);
            WriteNullable(json, "layer", row.Layer);
            WriteNullable(json, "image", row.Image);
            WriteNullable(json, "image_sha256", row.ImageSha256);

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
                json.WriteNumber("pass_index", item.Value);
                json.WriteNumber("pixels", item.Pixels);
                json.WriteStartArray("box");
                foreach (var value in item.Box)
                    json.WriteNumberValue(value);
                json.WriteEndArray();
                json.WriteString("rle", item.Counts);
                json.WriteEndObject();
            }
            json.WriteEndArray();

            json.WriteString("label_digest", RenderLabelDigest.OfFrame(row));
            json.WriteEndObject();
        }

        buffer.WriteByte((byte)'\n');
        return buffer.ToArray();
    }

    /// <summary>
    /// Writes a row, its limits applied (<see cref="Limit"/>).
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>The row as written.</returns>
    /// <exception cref="RenderAnnotatedFaultException">The blob would be too large (<see cref="RenderAnnotatedFault.ANNOTATIONS_TOO_LARGE"/>).</exception>
    public RenderAnnotationRow Write(RenderAnnotationRow row)
    {
        var (written, line) = Limit(row);
        if (m_written + line.Length > m_maxBytes)
            throw new RenderAnnotatedFaultException(RenderAnnotatedFault.ANNOTATIONS_TOO_LARGE);

        m_output.Write(line);
        m_written += line.Length;
        m_digests.Add(RenderLabelDigest.OfFrame(written));
        return written;
    }

    #endregion

    #region Tools

    private static void WriteNullable(Utf8JsonWriter json, string name, string? value)
    {
        if (value == null)
            json.WriteNull(name);
        else
            json.WriteString(name, value);
    }

    #endregion

    #region Properties

    /// <summary>
    /// The rows written.
    /// </summary>
    public int Rows => m_digests.Count;

    /// <summary>
    /// The bytes written.
    /// </summary>
    public long Length => m_written;

    /// <summary>
    /// The package's label digest over the rows written so far.
    /// </summary>
    public string PackageDigest => RenderLabelDigest.OfPackage(m_digests);

    #endregion
}
