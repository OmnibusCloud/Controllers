using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// One frame's row of a <c>render-annotations/1</c> blob, as <see cref="VisionAnnotationsReader"/>
/// takes it: every member is the row's own, held to the format. A row whose status is not <c>ok</c>
/// has no objects and no image.
/// </summary>
public sealed class VisionAnnotationRow : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionAnnotationRow other)
            return false;

        return Frame.Is(other.Frame)
               && Width.Is(other.Width)
               && Height.Is(other.Height)
               && Status.Is(other.Status)
               && Layer.Is(other.Layer)
               && Image.Is(other.Image)
               && ImageSha256.Is(other.ImageSha256)
               && Integral.Is(other.Integral)
               && Values.Is(other.Values)
               && BackgroundPixels.Is(other.BackgroundPixels)
               && Objects.Is(other.Objects)
               && LabelDigest.Is(other.LabelDigest);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionAnnotationRow Clone()
    {
        return new VisionAnnotationRow
        {
            Frame = Frame,
            Width = Width,
            Height = Height,
            Status = Status,
            Layer = Layer,
            Image = Image,
            ImageSha256 = ImageSha256,
            Integral = Integral,
            Values = [.. Values],
            BackgroundPixels = BackgroundPixels,
            Objects = [.. Objects.Select(item => item.Clone())],
            LabelDigest = LabelDigest
        };
    }

    #endregion

    #region Properties

    /// <summary><c>frame</c>.</summary>
    [ToString]
    public int Frame { get; init; }

    /// <summary><c>width</c>: the task's width.</summary>
    [ToString]
    public int Width { get; init; }

    /// <summary><c>height</c>: the task's height.</summary>
    [ToString]
    public int Height { get; init; }

    /// <summary><c>status</c>: one of Render's row statuses (<c>RenderAnnotationStatus</c>).</summary>
    [ToString]
    public string Status { get; init; } = string.Empty;

    /// <summary><c>layer</c>: the view layer of the object index; null when the index was not read.</summary>
    public string? Layer { get; init; }

    /// <summary><c>image</c>: the frame's entry in the archive; null unless the status is <c>ok</c>.</summary>
    public string? Image { get; init; }

    /// <summary><c>image_sha256</c>: the SHA-256 of the entry's bytes, lowercase hex; null unless the status is <c>ok</c>.</summary>
    public string? ImageSha256 { get; init; }

    /// <summary><c>index.integral</c>: every value of the channel is a finite integer.</summary>
    public bool Integral { get; init; }

    /// <summary><c>index.values</c>: the channel's distinct values, ascending, when every one is an integer in 0..32,767.</summary>
    public IReadOnlyList<int> Values { get; init; } = [];

    /// <summary><c>index.background_pixels</c>: the pixels whose value is 0.</summary>
    public long BackgroundPixels { get; init; }

    /// <summary><c>objects</c>: one per non-zero value, by ascending <c>pass_index</c>.</summary>
    public IReadOnlyList<VisionAnnotationObject> Objects { get; init; } = [];

    /// <summary><c>label_digest</c>: the frame's label digest (<see cref="VisionLabelDigest"/>).</summary>
    [ToString]
    public string LabelDigest { get; init; } = string.Empty;

    #endregion
}
