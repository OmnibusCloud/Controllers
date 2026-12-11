namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// One object of a frame, as the object index shows it: its index value (the object's <c>pass_index</c>),
/// its visible pixels, its box and its mask as COCO's compressed RLE.
/// </summary>
internal sealed class RenderRleObject
{
    #region Properties

    /// <summary>
    /// The object index value; 1 for a lone binary mask.
    /// </summary>
    public int Value { get; init; }

    /// <summary>
    /// The pixel count: COCO's area.
    /// </summary>
    public long Pixels { get; init; }

    /// <summary>
    /// <c>[x, y, w, h]</c> of the visible pixels, integers; <c>[0, 0, 0, 0]</c> for an empty mask
    /// (pycocotools' <c>toBbox</c>).
    /// </summary>
    public int[] Box { get; init; } = [0, 0, 0, 0];

    /// <summary>
    /// The run lengths, column-major, starting with the background run (which may be 0).
    /// </summary>
    public IReadOnlyList<uint> Runs { get; init; } = [];

    /// <summary>
    /// COCO's compressed RLE string (pycocotools' <c>rleToString</c>): ASCII 48..111.
    /// </summary>
    public string Counts { get; init; } = string.Empty;

    #endregion
}
