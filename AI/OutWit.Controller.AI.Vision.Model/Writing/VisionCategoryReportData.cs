using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// One class of the report (<c>vision-report/1</c>), over the frames in the dataset: its instances and
/// the frames they are in, their pixels, the median and the 5th and 95th percentiles of an instance's
/// area (nearest rank), the frames it covers more than 90 % of, and the frames without it. A host-side
/// value: it never travels.
/// </summary>
public sealed class VisionCategoryReportData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionCategoryReportData other)
            return false;

        return Id.Is(other.Id)
               && Name.Is(other.Name)
               && Instances.Is(other.Instances)
               && Frames.Is(other.Frames)
               && Pixels.Is(other.Pixels)
               && AreaMedian.Is(other.AreaMedian)
               && AreaP5.Is(other.AreaP5)
               && AreaP95.Is(other.AreaP95)
               && FramesDominant.Is(other.FramesDominant)
               && FramesWithout.Is(other.FramesWithout)
               && ShareWithout.Is(other.ShareWithout, tolerance);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionCategoryReportData Clone()
    {
        return new VisionCategoryReportData
        {
            Id = Id,
            Name = Name,
            Instances = Instances,
            Frames = Frames,
            Pixels = Pixels,
            AreaMedian = AreaMedian,
            AreaP5 = AreaP5,
            AreaP95 = AreaP95,
            FramesDominant = FramesDominant,
            FramesWithout = FramesWithout,
            ShareWithout = ShareWithout
        };
    }

    #endregion

    #region Properties

    /// <summary><c>id</c>: the category's id.</summary>
    [ToString]
    public int Id { get; init; }

    /// <summary><c>name</c>: the category's name.</summary>
    [ToString]
    public string Name { get; init; } = "";

    /// <summary><c>instances</c>: its objects over the dataset's frames.</summary>
    [ToString]
    public long Instances { get; init; }

    /// <summary><c>frames</c>: the frames it is in.</summary>
    [ToString]
    public long Frames { get; init; }

    /// <summary><c>pixels</c>: its pixels, all instances together.</summary>
    public long Pixels { get; init; }

    /// <summary><c>area.median</c>: an instance's area at the median (nearest rank); null without an instance.</summary>
    public long? AreaMedian { get; init; }

    /// <summary><c>area.p5</c>: at the 5th percentile; null without an instance.</summary>
    public long? AreaP5 { get; init; }

    /// <summary><c>area.p95</c>: at the 95th percentile; null without an instance.</summary>
    public long? AreaP95 { get; init; }

    /// <summary><c>frames_dominant</c>: the frames whose pixels it covers more than 90 % of.</summary>
    public long FramesDominant { get; init; }

    /// <summary><c>frames_without</c>: the dataset's frames it is not in.</summary>
    public long FramesWithout { get; init; }

    /// <summary><c>share_without</c>: those as a share of the dataset's frames, to six decimals; 0 for an empty dataset.</summary>
    public double ShareWithout { get; init; }

    #endregion
}
