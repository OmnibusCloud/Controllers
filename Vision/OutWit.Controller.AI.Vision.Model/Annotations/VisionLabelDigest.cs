using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// The label digests of <c>render-annotations/1</c>, bit for bit as Render computes them. A frame's
/// digest is the SHA-256, lowercase hex, of the canonical UTF-8 text of its labels:
/// <code>{"frame":F,"width":W,"height":H,"index":{"integral":B,"values":[...],"background_pixels":N},"objects":[{"pass_index":P,"pixels":N,"box":[X,Y,W,H],"rle":"..."},...]}</code>
/// the keys in that order, the objects by ascending <c>pass_index</c>, no whitespace, integers in
/// decimal, <c>true</c>/<c>false</c>, and each text as Python's
/// <c>json.dumps(labels, separators=(",", ":"))</c> writes it (ASCII only: a quote and a backslash
/// escaped, a control character and anything past ASCII as <c>\uXXXX</c>; the RLE's alphabet needs
/// one escape, a backslash written as two). A package's digest is the SHA-256 of its frames' digests,
/// each as lowercase hex followed by a line feed, the last one included, in frame order. The status,
/// the layer, the image and its digest, times and versions are never in either.
/// </summary>
public static class VisionLabelDigest
{
    #region Functions

    /// <summary>
    /// The canonical text of a frame's labels.
    /// </summary>
    /// <param name="row">The frame's row.</param>
    /// <returns>The text.</returns>
    public static string CanonicalText(VisionAnnotationRow row)
    {
        var text = new StringBuilder(128 + row.Objects.Sum(item => item.Rle.Length + 64));
        text.Append("{\"frame\":").Append(Number(row.Frame))
            .Append(",\"width\":").Append(Number(row.Width))
            .Append(",\"height\":").Append(Number(row.Height))
            .Append(",\"index\":{\"integral\":").Append(row.Integral ? "true" : "false")
            .Append(",\"values\":[");
        for (var i = 0; i < row.Values.Count; i++)
        {
            if (i > 0)
                text.Append(',');
            text.Append(Number(row.Values[i]));
        }

        text.Append("],\"background_pixels\":").Append(Number(row.BackgroundPixels))
            .Append("},\"objects\":[");

        var first = true;
        foreach (var item in row.Objects.OrderBy(item => item.PassIndex))
        {
            if (!first)
                text.Append(',');
            first = false;

            text.Append("{\"pass_index\":").Append(Number(item.PassIndex))
                .Append(",\"pixels\":").Append(Number(item.Pixels))
                .Append(",\"box\":[");
            for (var i = 0; i < item.Box.Count; i++)
            {
                if (i > 0)
                    text.Append(',');
                text.Append(Number(item.Box[i]));
            }

            text.Append("],\"rle\":");
            AppendString(text, item.Rle);
            text.Append('}');
        }

        text.Append("]}");
        return text.ToString();
    }

    /// <summary>
    /// A frame's label digest.
    /// </summary>
    /// <param name="row">The frame's row.</param>
    /// <returns>The SHA-256 of its canonical text, lowercase hex.</returns>
    public static string OfFrame(VisionAnnotationRow row)
    {
        return Hex(SHA256.HashData(Encoding.UTF8.GetBytes(CanonicalText(row))));
    }

    /// <summary>
    /// A package's label digest.
    /// </summary>
    /// <param name="frameDigests">Its frames' digests, lowercase hex, in frame order.</param>
    /// <returns>The SHA-256 of the digests, each followed by a line feed, lowercase hex.</returns>
    public static string OfPackage(IEnumerable<string> frameDigests)
    {
        var text = new StringBuilder();
        foreach (var digest in frameDigests)
            text.Append(digest).Append('\n');

        return Hex(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    /// <summary>
    /// Bytes as lowercase hex.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The hex.</returns>
    public static string Hex(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(bytes);
    }

    /// <summary>
    /// Whether a text is a SHA-256 as the format writes one: 64 lowercase hex digits.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>True when it is.</returns>
    public static bool IsSha256(string? text)
    {
        return text is { Length: 64 } && text.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
    }

    #endregion

    #region Tools

    private static string Number(long value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A text as Python's json.dumps writes it with ensure_ascii.
    /// </summary>
    private static void AppendString(StringBuilder text, string value)
    {
        text.Append('"');
        foreach (var character in value)
        {
            switch (character)
            {
                case '"':
                    text.Append("\\\"");
                    break;
                case '\\':
                    text.Append("\\\\");
                    break;
                case '\n':
                    text.Append("\\n");
                    break;
                case '\r':
                    text.Append("\\r");
                    break;
                case '\t':
                    text.Append("\\t");
                    break;
                case '\b':
                    text.Append("\\b");
                    break;
                case '\f':
                    text.Append("\\f");
                    break;
                default:
                    if (character < 0x20 || character > 0x7e)
                        text.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                    else
                        text.Append(character);
                    break;
            }
        }

        text.Append('"');
    }

    #endregion
}
