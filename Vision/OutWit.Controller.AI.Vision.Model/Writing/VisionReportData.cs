using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// The report of a run (<c>vision-report/1</c>): its frames by status and by assurance, the frames
/// without any object, every class in numbers, the structural failures by word, the shards and their
/// bytes, the options as resolved, the sampling and whether it happened, and the alarms. It holds no
/// time of a machine, no device and no render backend. A host-side value: it never travels.
/// </summary>
public sealed class VisionReportData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionReportData other)
            return false;

        return Name.Is(other.Name)
               && Frames.Is(other.Frames)
               && ByStatus.Is(other.ByStatus)
               && ByAssurance.Is(other.ByAssurance)
               && WithoutObjects.Is(other.WithoutObjects)
               && Categories.Is(other.Categories)
               && StructuralByWord.Is(other.StructuralByWord)
               && Shards.Is(other.Shards)
               && ShardBytesMin.Is(other.ShardBytesMin)
               && ShardBytesMedian.Is(other.ShardBytesMedian)
               && ShardBytesMax.Is(other.ShardBytesMax)
               && Options.Is(other.Options, tolerance)
               && SamplingRate.Is(other.SamplingRate, tolerance)
               && Sampling.Is(other.Sampling)
               && Alarms.Is(other.Alarms);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionReportData Clone()
    {
        return new VisionReportData
        {
            Name = Name,
            Frames = Frames,
            ByStatus = [.. ByStatus.Select(item => item.Clone())],
            ByAssurance = [.. ByAssurance.Select(item => item.Clone())],
            WithoutObjects = WithoutObjects,
            Categories = [.. Categories.Select(item => item.Clone())],
            StructuralByWord = [.. StructuralByWord.Select(item => item.Clone())],
            Shards = Shards,
            ShardBytesMin = ShardBytesMin,
            ShardBytesMedian = ShardBytesMedian,
            ShardBytesMax = ShardBytesMax,
            Options = Options.Clone(),
            SamplingRate = SamplingRate,
            Sampling = Sampling,
            Alarms = [.. Alarms]
        };
    }

    #endregion

    #region Properties

    /// <summary><c>name</c>: the dataset's name.</summary>
    [ToString]
    public string Name { get; init; } = "";

    /// <summary><c>frames.total</c>: the frames the report counts, every status together.</summary>
    [ToString]
    public long Frames { get; init; }

    /// <summary><c>frames.by_status</c>: by every word of <see cref="VisionRunWords.STATUSES"/>.</summary>
    public List<VisionCountData> ByStatus { get; init; } = [];

    /// <summary><c>frames.by_assurance</c>: the dataset's frames, by every word of <see cref="VisionRunWords.ASSURANCES"/>.</summary>
    public List<VisionCountData> ByAssurance { get; init; } = [];

    /// <summary><c>frames.without_objects</c>: the dataset's frames without any object.</summary>
    public long WithoutObjects { get; init; }

    /// <summary><c>categories</c>: every class of the manifest, in its order.</summary>
    public List<VisionCategoryReportData> Categories { get; init; } = [];

    /// <summary><c>structural_by_word</c>: by every word of <see cref="VisionRunWords.STRUCTURAL_WORDS"/>.</summary>
    public List<VisionCountData> StructuralByWord { get; init; } = [];

    /// <summary><c>shards.count</c>.</summary>
    [ToString]
    public int Shards { get; init; }

    /// <summary><c>shards.image_bytes.min</c>: null without a shard.</summary>
    public long? ShardBytesMin { get; init; }

    /// <summary><c>shards.image_bytes.median</c> (nearest rank): null without a shard.</summary>
    public long? ShardBytesMedian { get; init; }

    /// <summary><c>shards.image_bytes.max</c>: null without a shard.</summary>
    public long? ShardBytesMax { get; init; }

    /// <summary><c>options</c>: the options as the run used them.</summary>
    public VisionOptionsData Options { get; init; } = new();

    /// <summary><c>sampling.rate</c>: the share of chunks the run asked to render twice; 0 for none.</summary>
    public double SamplingRate { get; init; }

    /// <summary><c>sampling.state</c>: one of <see cref="VisionRunWords.SAMPLINGS"/>.</summary>
    [ToString]
    public string Sampling { get; init; } = "";

    /// <summary><c>alarms</c>: words of <see cref="VisionRunWords.ALARMS"/>, in that list's order, each once.</summary>
    public List<string> Alarms { get; init; } = [];

    #endregion
}
