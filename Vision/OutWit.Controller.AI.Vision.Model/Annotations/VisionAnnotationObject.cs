using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Annotations;

/// <summary>
/// One object of a <c>render-annotations/1</c> row: its <c>pass_index</c>, its visible pixels, its box
/// and its mask as COCO's compressed RLE (<c>{"size": [height, width], "counts": rle}</c> for
/// pycocotools).
/// </summary>
public sealed class VisionAnnotationObject : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionAnnotationObject other)
            return false;

        return PassIndex.Is(other.PassIndex)
               && Pixels.Is(other.Pixels)
               && Box.Is(other.Box)
               && Rle.Is(other.Rle);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionAnnotationObject Clone()
    {
        return new VisionAnnotationObject
        {
            PassIndex = PassIndex,
            Pixels = Pixels,
            Box = [.. Box],
            Rle = Rle
        };
    }

    #endregion

    #region Properties

    /// <summary><c>pass_index</c>: the object index value, 1..32,767.</summary>
    [ToString]
    public int PassIndex { get; init; }

    /// <summary><c>pixels</c>: the visible pixels, COCO's area.</summary>
    [ToString]
    public long Pixels { get; init; }

    /// <summary><c>box</c>: <c>[x, y, w, h]</c> of the visible pixels, integers.</summary>
    public IReadOnlyList<int> Box { get; init; } = [0, 0, 0, 0];

    /// <summary><c>rle</c>: COCO's compressed RLE of the mask, column-major.</summary>
    public string Rle { get; init; } = string.Empty;

    #endregion
}
