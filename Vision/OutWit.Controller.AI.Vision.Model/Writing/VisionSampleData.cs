using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// One line of <c>samples.jsonl</c> (<c>vision-samples/1</c>): a frame of the range, excluded frames
/// too, with its status, the structural check it failed, its shard and objects when it is in the
/// dataset, the assurance of its labels and its label digest when its chunk settled. A host-side value:
/// it never travels.
/// </summary>
public sealed class VisionSampleData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionSampleData other)
            return false;

        return Frame.Is(other.Frame)
               && Status.Is(other.Status)
               && Structural.Is(other.Structural)
               && Shard.Is(other.Shard)
               && Objects.Is(other.Objects)
               && Assurance.Is(other.Assurance)
               && LabelDigest.Is(other.LabelDigest);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionSampleData Clone()
    {
        return new VisionSampleData
        {
            Frame = Frame,
            Status = Status,
            Structural = Structural,
            Shard = Shard,
            Objects = Objects,
            Assurance = Assurance,
            LabelDigest = LabelDigest
        };
    }

    #endregion

    #region Properties

    /// <summary><c>frame</c>.</summary>
    [ToString]
    public int Frame { get; init; }

    /// <summary><c>status</c>: one of <see cref="VisionRunWords.STATUSES"/>.</summary>
    [ToString]
    public string Status { get; init; } = "";

    /// <summary><c>structural</c>: the check it failed (<see cref="VisionRunWords.STRUCTURAL_WORDS"/>); null unless its status is <c>structural</c>.</summary>
    [ToString]
    public string? Structural { get; init; }

    /// <summary><c>shard</c>: its shard; null unless it is in the dataset.</summary>
    [ToString]
    public string? Shard { get; init; }

    /// <summary><c>objects</c>: its objects; null unless it is in the dataset.</summary>
    [ToString]
    public int? Objects { get; init; }

    /// <summary><c>assurance</c>: its chunk's (<see cref="VisionRunWords.ASSURANCES"/>); null when the chunk did not settle.</summary>
    [ToString]
    public string? Assurance { get; init; }

    /// <summary><c>label_digest</c>: its digest in the settled answer; null when the chunk did not settle.</summary>
    public string? LabelDigest { get; init; }

    #endregion
}
