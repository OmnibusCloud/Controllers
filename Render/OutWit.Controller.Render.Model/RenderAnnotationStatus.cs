namespace OutWit.Controller.Render.Model;

/// <summary>
/// The status words of a <c>render-annotations/1</c> row: <see cref="OK"/>, or the one structural check
/// the frame failed. A frame that fails one keeps its row, with no objects and no image; it fails the same
/// way on every machine, since its labels are deterministic.
/// </summary>
public static class RenderAnnotationStatus
{
    #region Constants

    /// <summary>
    /// The frame's labels and image are as they should be.
    /// </summary>
    public const string OK = "ok";

    /// <summary>
    /// A value of the object index channel is not finite or not an integer.
    /// </summary>
    public const string INDEX_NOT_INTEGRAL = "index_not_integral";

    /// <summary>
    /// An integer of the object index channel lies outside 0..32,767.
    /// </summary>
    public const string INDEX_OUT_OF_RANGE = "index_out_of_range";

    /// <summary>
    /// The EXR's windows or the PNG are not the task's resolution.
    /// </summary>
    public const string SIZE_MISMATCH = "size_mismatch";

    /// <summary>
    /// The PNG is not an 8-bit RGB PNG (another colour type or depth, a damaged chunk, an unknown critical chunk).
    /// </summary>
    public const string IMAGE_INVALID = "image_invalid";

    /// <summary>
    /// The frame's labels are larger than a row may be: more than 4,096 objects, or a row over 1 MiB.
    /// </summary>
    public const string LABELS_TOO_LARGE = "labels_too_large";

    #endregion

    #region Properties

    /// <summary>
    /// Every status word, in the order the checks run (after <see cref="OK"/>).
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        OK, SIZE_MISMATCH, INDEX_NOT_INTEGRAL, INDEX_OUT_OF_RANGE, IMAGE_INVALID, LABELS_TOO_LARGE
    ];

    #endregion
}
