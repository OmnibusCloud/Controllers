namespace OutWit.Controller.AI.Vision.Spike.Labels;

/// <summary>
/// One object of a frame: its index value, its visible pixels, its box and its COCO compressed RLE.
/// </summary>
internal sealed class RleObject
{
    #region Properties

    /// <summary>
    /// The object index value (Blender's pass_index); 1 for a lone binary mask.
    /// </summary>
    public int Value { get; init; }

    /// <summary>
    /// The pixel count: COCO's area.
    /// </summary>
    public long Pixels { get; init; }

    /// <summary>
    /// [x, y, w, h] of the visible pixels, integers; [0, 0, 0, 0] for an empty mask (pycocotools' toBbox).
    /// </summary>
    public int[] Box { get; init; } = [0, 0, 0, 0];

    /// <summary>
    /// The run lengths, column-major, starting with the background run (which may be 0).
    /// </summary>
    public IReadOnlyList<uint> Runs { get; init; } = [];

    /// <summary>
    /// COCO's compressed RLE string (pycocotools' rleToString).
    /// </summary>
    public string Counts { get; init; } = "";

    #endregion
}
