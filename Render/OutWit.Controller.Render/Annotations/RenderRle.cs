using System.Text;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// COCO's compressed RLE, byte for byte as pycocotools writes it (<c>maskApi.c</c>: <c>rleEncode</c>,
/// <c>rleToString</c>, <c>rleToBbox</c>), with each object's pixel count and box from the same pass.
/// <para>
/// The mask is read column-major (down each column, columns left to right). The runs alternate
/// background and object, starting with background, so the first run is 0 when the first pixel is the
/// object; the last run is never 0. The string writes each run (from the fourth on, as the difference
/// to the run two before) in 5-bit groups, low first, each group + 48, with 0x20 set when more follow.
/// </para>
/// </summary>
internal static class RenderRle
{
    #region Constants

    /// <summary>
    /// The largest object index value a label may have (Blender's <c>pass_index</c> range).
    /// </summary>
    public const int MAX_VALUE = 32767;

    #endregion

    #region Functions

    /// <summary>
    /// Every object of an object index image in one column-major pass: each non-zero value's runs,
    /// pixel count and box.
    /// </summary>
    /// <param name="index">The index image, row-major from the top, width × height values.</param>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <returns>The objects by ascending value.</returns>
    /// <exception cref="ArgumentException">The image is not width × height values.</exception>
    /// <exception cref="InvalidDataException">A value is not finite, not an integer or outside 0..32,767.</exception>
    public static IReadOnlyList<RenderRleObject> Encode(ReadOnlySpan<float> index, int width, int height)
    {
        CheckSize(index.Length, width, height);
        var builders = new Dictionary<int, RenderRleBuilder>();
        RenderRleBuilder? current = null;
        var previous = 0;
        long position = 0;
        for (var x = 0; x < width; x++)
        {
            for (var y = 0; y < height; y++, position++)
            {
                var value = ToValue(index[y * width + x]);
                if (value != previous)
                {
                    current?.Exit(position);
                    if (value == 0)
                        current = null;
                    else
                    {
                        if (!builders.TryGetValue(value, out current))
                        {
                            current = new RenderRleBuilder(value);
                            builders.Add(value, current);
                        }
                        current.Enter(position);
                    }
                    previous = value;
                }

                current?.Add(x, y);
            }
        }

        return builders.Values
            .OrderBy(me => me.Value)
            .Select(me => me.Finish(position))
            .ToList();
    }

    /// <summary>
    /// One binary mask: any non-zero byte is the object. An empty mask gives one run, the whole frame.
    /// </summary>
    /// <param name="mask">The mask, row-major from the top.</param>
    /// <param name="width">Its width.</param>
    /// <param name="height">Its height.</param>
    /// <returns>The object, with value 1.</returns>
    /// <exception cref="ArgumentException">The mask is not width × height values.</exception>
    public static RenderRleObject EncodeMask(ReadOnlySpan<byte> mask, int width, int height)
    {
        CheckSize(mask.Length, width, height);
        var builder = new RenderRleBuilder(1);
        var inside = false;
        long position = 0;
        for (var x = 0; x < width; x++)
        {
            for (var y = 0; y < height; y++, position++)
            {
                var set = mask[y * width + x] != 0;
                if (set != inside)
                {
                    if (set)
                        builder.Enter(position);
                    else
                        builder.Exit(position);
                    inside = set;
                }

                if (set)
                    builder.Add(x, y);
            }
        }

        return builder.Finish(position);
    }

    /// <summary>
    /// pycocotools' <c>rleToString</c>.
    /// </summary>
    /// <param name="runs">The run lengths.</param>
    /// <returns>The compressed string (ASCII 48..111).</returns>
    public static string ToCompressedString(IReadOnlyList<uint> runs)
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
                text.Append((char)(c + 48));
            }
        }
        return text.ToString();
    }

    #endregion

    #region Tools

    private static void CheckSize(int length, int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height != length)
            throw new ArgumentException($"{length} values for {width}x{height}");
    }

    private static int ToValue(float value)
    {
        if (!float.IsFinite(value) || value != MathF.Floor(value) || value < 0 || value > MAX_VALUE)
            throw new InvalidDataException($"object index value {value} is not an integer in 0..{MAX_VALUE}");
        return (int)value;
    }

    #endregion
}
