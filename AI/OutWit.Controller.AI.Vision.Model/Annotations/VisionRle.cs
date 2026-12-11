using System.Text;

namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// COCO's compressed RLE as pycocotools reads and writes it (<c>maskApi.c</c>: <c>rleFrString</c>,
/// <c>rleToString</c>, <c>rleToBbox</c>, <c>rleArea</c>), and nothing looser.
/// <para>
/// A mask is read column-major (down each column, columns left to right). Its runs alternate
/// background and object, starting with background, so the first run is 0 when the first pixel is the
/// object. The string writes each run (from the fourth on, as the difference to the run two before) in
/// 5-bit groups, low first, each group + 48, with 0x20 set when more follow; its alphabet is ASCII
/// 48..111.
/// </para>
/// <para>
/// <see cref="TryDecode"/> takes only a string pycocotools' encoder could have written for a mask of
/// the frame: every character in the alphabet, no run cut short, the runs summing to the frame, no run
/// but the first empty, and the string the one the encoder writes for those runs. A row whose RLE is
/// anything else is no row Render writes.
/// </para>
/// </summary>
public static class VisionRle
{
    #region Constants

    /// <summary>
    /// The first character of the alphabet.
    /// </summary>
    public const char FIRST = '0';

    /// <summary>
    /// The last character of the alphabet (48 + 63).
    /// </summary>
    public const char LAST = 'o';

    // A run of a frame of at most 2^32 - 1 pixels is written in at most seven 5-bit groups.
    private const int MAX_GROUPS = 7;

    #endregion

    #region Functions

    /// <summary>
    /// Reads a compressed RLE string of a mask of a frame.
    /// </summary>
    /// <param name="counts">The string.</param>
    /// <param name="width">The frame's width.</param>
    /// <param name="height">The frame's height.</param>
    /// <param name="runs">The run lengths, column-major, starting with the background run; empty when refused.</param>
    /// <returns>True when the string is one pycocotools writes for a mask of a frame of this size.</returns>
    public static bool TryDecode(string counts, int width, int height, out uint[] runs)
    {
        runs = [];
        if (width <= 0 || height <= 0)
            return false;

        var area = (long)width * height;
        if (area > uint.MaxValue || counts.Length == 0)
            return false;

        var values = new List<long>(counts.Length);
        var position = 0;
        while (position < counts.Length)
        {
            long x = 0;
            var groups = 0;
            var more = true;
            while (more)
            {
                if (position >= counts.Length || groups >= MAX_GROUPS)
                    return false;

                var character = counts[position];
                if (character < FIRST || character > LAST)
                    return false;

                long c = character - FIRST;
                x |= (c & 0x1f) << (5 * groups);
                more = (c & 0x20) != 0;
                position++;
                groups++;
                if (!more && (c & 0x10) != 0)
                    x |= -1L << (5 * groups);
            }

            if (values.Count > 2)
                x += values[^2];
            if (x < 0 || x > area)
                return false;

            values.Add(x);
        }

        long total = 0;
        for (var i = 0; i < values.Count; i++)
        {
            if (i > 0 && values[i] == 0)
                return false;

            total += values[i];
        }

        if (total != area)
            return false;

        var decoded = values.Select(value => (uint)value).ToArray();
        if (!string.Equals(Encode(decoded), counts, StringComparison.Ordinal))
            return false;

        runs = decoded;
        return true;
    }

    /// <summary>
    /// pycocotools' <c>rleToString</c>: the compressed string of run lengths.
    /// </summary>
    /// <param name="runs">The run lengths.</param>
    /// <returns>The string (ASCII 48..111).</returns>
    public static string Encode(IReadOnlyList<uint> runs)
    {
        var text = new StringBuilder(runs.Count * 2);
        for (var i = 0; i < runs.Count; i++)
        {
            long x = runs[i];
            if (i > 2)
                x -= runs[i - 2];

            var more = true;
            while (more)
            {
                var c = x & 0x1f;
                x >>= 5;
                more = (c & 0x10) != 0 ? x != -1 : x != 0;
                if (more)
                    c |= 0x20;
                text.Append((char)(c + FIRST));
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// The runs of a mask, as pycocotools' <c>rleEncode</c> gives them.
    /// </summary>
    /// <param name="mask">The mask, column-major: any value but 0 is the object.</param>
    /// <returns>The run lengths, starting with the background run (0 when the first pixel is the object).</returns>
    public static uint[] RunsOf(ReadOnlySpan<bool> mask)
    {
        var runs = new List<uint>();
        var inside = false;
        uint length = 0;
        foreach (var value in mask)
        {
            if (value != inside)
            {
                runs.Add(length);
                length = 0;
                inside = value;
            }

            length++;
        }

        runs.Add(length);
        return [.. runs];
    }

    /// <summary>
    /// The pixels of a mask: the sum of its object runs (pycocotools' <c>rleArea</c>).
    /// </summary>
    /// <param name="runs">The run lengths.</param>
    /// <returns>The pixel count.</returns>
    public static long PixelsOf(IReadOnlyList<uint> runs)
    {
        long pixels = 0;
        for (var i = 1; i < runs.Count; i += 2)
            pixels += runs[i];

        return pixels;
    }

    /// <summary>
    /// The box of a mask, <c>[x, y, w, h]</c> of its visible pixels, as pycocotools' <c>toBbox</c> gives
    /// it for a mask whose runs a frame holds (a run that crosses into the next column covers the last
    /// row of one and the first of the other, so the box then spans the whole height); <c>[0, 0, 0, 0]</c>
    /// for an empty mask.
    /// </summary>
    /// <param name="runs">The run lengths, column-major.</param>
    /// <param name="height">The frame's height.</param>
    /// <returns>The box.</returns>
    public static int[] BoxOf(IReadOnlyList<uint> runs, int height)
    {
        long minX = long.MaxValue, minY = long.MaxValue, maxX = -1, maxY = -1;
        long position = 0;
        for (var i = 0; i < runs.Count; i++)
        {
            var length = (long)runs[i];
            if (i % 2 == 1 && length > 0)
            {
                var first = position;
                var last = position + length - 1;
                var firstX = first / height;
                var lastX = last / height;
                minX = Math.Min(minX, firstX);
                maxX = Math.Max(maxX, lastX);
                if (firstX != lastX)
                {
                    minY = 0;
                    maxY = height - 1;
                }
                else
                {
                    minY = Math.Min(minY, first % height);
                    maxY = Math.Max(maxY, last % height);
                }
            }

            position += length;
        }

        return maxX < 0
            ? [0, 0, 0, 0]
            : [(int)minX, (int)minY, (int)(maxX - minX + 1), (int)(maxY - minY + 1)];
    }

    /// <summary>
    /// Writes a mask into a label image: every pixel of the object's runs takes its value.
    /// </summary>
    /// <param name="runs">The run lengths, column-major.</param>
    /// <param name="value">The object's value.</param>
    /// <param name="labels">The label image, column-major.</param>
    /// <returns>False when a pixel of the object already had another object's value.</returns>
    public static bool Paint(IReadOnlyList<uint> runs, int value, Span<int> labels)
    {
        long position = 0;
        var free = true;
        for (var i = 0; i < runs.Count; i++)
        {
            var length = (long)runs[i];
            if (i % 2 == 1)
            {
                var span = labels.Slice((int)position, (int)length);
                foreach (var label in span)
                {
                    if (label != 0)
                        free = false;
                }

                span.Fill(value);
            }

            position += length;
        }

        return free;
    }

    #endregion
}
