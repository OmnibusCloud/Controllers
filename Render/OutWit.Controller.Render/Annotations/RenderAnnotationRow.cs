using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Annotations;

/// <summary>
/// One frame's row of a <c>render-annotations/1</c> blob, before it is written
/// (<see cref="RenderAnnotationsWriter"/>). A row whose status is not
/// <see cref="RenderAnnotationStatus.OK"/> has no objects and no image.
/// </summary>
internal sealed class RenderAnnotationRow
{
    #region Properties

    /// <summary>
    /// The frame.
    /// </summary>
    public int Frame { get; init; }

    /// <summary>
    /// The task's width.
    /// </summary>
    public int Width { get; init; }

    /// <summary>
    /// The task's height.
    /// </summary>
    public int Height { get; init; }

    /// <summary>
    /// One of <see cref="RenderAnnotationStatus"/>'s words.
    /// </summary>
    public string Status { get; init; } = RenderAnnotationStatus.OK;

    /// <summary>
    /// The view layer of the object index; null when the index was not read.
    /// </summary>
    public string? Layer { get; init; }

    /// <summary>
    /// The image's entry in the archive; null unless the status is ok.
    /// </summary>
    public string? Image { get; init; }

    /// <summary>
    /// The SHA-256 of the image's bytes in the archive, lowercase hex; null unless the status is ok.
    /// </summary>
    public string? ImageSha256 { get; init; }

    /// <summary>
    /// Whether every value of the object index channel is a finite integer; false when it was not read.
    /// </summary>
    public bool Integral { get; init; }

    /// <summary>
    /// The channel's distinct values, ascending, when every one is an integer in 0..32,767; else empty.
    /// </summary>
    public IReadOnlyList<int> Values { get; init; } = [];

    /// <summary>
    /// The pixels whose value is 0; 0 when the index was not read.
    /// </summary>
    public long BackgroundPixels { get; init; }

    /// <summary>
    /// The objects, by ascending value; empty unless the status is ok.
    /// </summary>
    public IReadOnlyList<RenderRleObject> Objects { get; init; } = [];

    #endregion
}
