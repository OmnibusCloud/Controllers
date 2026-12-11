using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// The label digests of <c>render-annotations/1</c>. A frame's digest is the SHA-256 of the canonical UTF-8
/// text of its labels:
/// <code>{"frame":F,"width":W,"height":H,"index":{"integral":B,"values":[...],"background_pixels":N},"objects":[{"pass_index":P,"pixels":N,"box":[X,Y,W,H],"rle":"..."},...]}</code>
/// with the keys in that order, the objects by ascending <c>pass_index</c>, no whitespace, integers in
/// decimal, <c>true</c>/<c>false</c>, and the RLE as a JSON string (its alphabet, ASCII 48..111, needs one
/// escape: a backslash is written as two). A package's digest is the SHA-256 of its frames' digests, each
/// as lowercase hex followed by a line feed, in frame order. Images, image digests, times and versions are
/// never in either: two machines that rendered the same labels give the same digests.
/// </summary>
internal static class RenderLabelDigest
{
    #region Functions

    /// <summary>
    /// The canonical text of a frame's labels.
    /// </summary>
    /// <param name="row">The frame's row.</param>
    /// <returns>The text.</returns>
    public static string CanonicalText(RenderAnnotationRow row)
    {
        var text = new StringBuilder(128 + row.Objects.Sum(me => me.Counts.Length + 64));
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
        for (var i = 0; i < row.Objects.Count; i++)
        {
            var item = row.Objects[i];
            if (i > 0)
                text.Append(',');
            text.Append("{\"pass_index\":").Append(Number(item.Value))
                .Append(",\"pixels\":").Append(Number(item.Pixels))
                .Append(",\"box\":[").Append(string.Join(',', item.Box.Select(value => Number(value))))
                .Append("],\"rle\":\"");
            foreach (var character in item.Counts)
            {
                if (character is '\\' or '"')
                    text.Append('\\');
                text.Append(character);
            }

            text.Append("\"}");
        }

        text.Append("]}");
        return text.ToString();
    }

    /// <summary>
    /// A frame's label digest.
    /// </summary>
    /// <param name="row">The frame's row.</param>
    /// <returns>The SHA-256 of its canonical text, lowercase hex.</returns>
    public static string OfFrame(RenderAnnotationRow row)
    {
        return Hex(SHA256.HashData(Encoding.UTF8.GetBytes(CanonicalText(row))));
    }

    /// <summary>
    /// A package's label digest.
    /// </summary>
    /// <param name="frameDigests">Its frames' digests, lowercase hex, in frame order.</param>
    /// <returns>The SHA-256 of the digests, one a line, lowercase hex.</returns>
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

    #endregion

    #region Tools

    private static string Number(long value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    #endregion
}
