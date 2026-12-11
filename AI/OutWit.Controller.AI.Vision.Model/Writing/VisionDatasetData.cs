using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// The dataset's index (<c>vision-dataset/1</c>, <c>dataset.json</c>): its name and frame range, the
/// images and annotations it holds, its shards in the chunks' frame order, the frames it excludes by
/// status and the frames it holds by assurance. A host-side value: it never travels.
/// </summary>
public sealed class VisionDatasetData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionDatasetData other)
            return false;

        return Name.Is(other.Name)
               && FirstFrame.Is(other.FirstFrame)
               && LastFrame.Is(other.LastFrame)
               && Images.Is(other.Images)
               && Annotations.Is(other.Annotations)
               && Categories.Is(other.Categories)
               && Shards.Is(other.Shards)
               && Excluded.Is(other.Excluded)
               && Assurance.Is(other.Assurance);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionDatasetData Clone()
    {
        return new VisionDatasetData
        {
            Name = Name,
            FirstFrame = FirstFrame,
            LastFrame = LastFrame,
            Images = Images,
            Annotations = Annotations,
            Categories = Categories,
            Shards = [.. Shards.Select(item => item.Clone())],
            Excluded = [.. Excluded.Select(item => item.Clone())],
            Assurance = [.. Assurance.Select(item => item.Clone())]
        };
    }

    #endregion

    #region Properties

    /// <summary><c>name</c>: the manifest's name.</summary>
    [ToString]
    public string Name { get; init; } = "";

    /// <summary><c>frames.first</c>.</summary>
    [ToString]
    public int FirstFrame { get; init; }

    /// <summary><c>frames.last</c>.</summary>
    [ToString]
    public int LastFrame { get; init; }

    /// <summary><c>images</c>: the frames in the dataset (status <c>ok</c>).</summary>
    [ToString]
    public long Images { get; init; }

    /// <summary><c>annotations</c>: the objects of those frames.</summary>
    [ToString]
    public long Annotations { get; init; }

    /// <summary><c>categories</c>: the manifest's classes.</summary>
    [ToString]
    public int Categories { get; init; }

    /// <summary><c>shards</c>: in the chunks' frame order; a chunk without a frame in the dataset has none.</summary>
    public List<VisionShardData> Shards { get; init; } = [];

    /// <summary><c>excluded</c>: the frames left out, by every word of <see cref="VisionDocuments.EXCLUDED"/>.</summary>
    public List<VisionCountData> Excluded { get; init; } = [];

    /// <summary><c>assurance</c>: the dataset's frames, by every word of <see cref="VisionRunWords.ASSURANCES"/>.</summary>
    public List<VisionCountData> Assurance { get; init; } = [];

    #endregion
}
