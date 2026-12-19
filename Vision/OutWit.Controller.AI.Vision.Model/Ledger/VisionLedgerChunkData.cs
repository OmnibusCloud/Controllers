using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Ledger;

/// <summary>
/// One chunk of a run as the settlement left it: every result that came back for it, how it was
/// settled (the assurance of its labels, or none for a dispute that stands and a chunk without an
/// answer), how its copies agreed, its dispute, why it went out again, the settled label digest, the
/// answer whose archive and rows the dataset takes (the first by the ascending SHA-256 of its archive
/// among those whose labels are the settled ones: nothing of a machine), and its frames.
/// </summary>
[MemoryPackable]
// Explicit MemoryPackOrder pins the wire layout to the declaration order. A published layout
// changes only behind a version fence, so that no reader of the old layout is ever handed the
// new one: MemoryPack throws on a payload of more members than its reader knows, and a member a
// sender may not have arrives as its type's default (null for a text or a list), never as its
// initializer; such a member starts at that default, and a reference one is declared nullable.
public sealed partial class VisionLedgerChunkData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionLedgerChunkData other)
            return false;

        return Index.Is(other.Index)
               && FirstFrame.Is(other.FirstFrame)
               && LastFrame.Is(other.LastFrame)
               && Answers.Is(other.Answers)
               && Assurance.Is(other.Assurance)
               && Agreement.Is(other.Agreement)
               && DisputeCause.Is(other.DisputeCause)
               && DisputeOutcome.Is(other.DisputeOutcome)
               && FramesThatDiffer.Is(other.FramesThatDiffer)
               && RepairReason.Is(other.RepairReason)
               && LabelDigest.Is(other.LabelDigest)
               && ImagesBlobId.Is(other.ImagesBlobId)
               && ImagesSha256.Is(other.ImagesSha256)
               && ImagesBytes.Is(other.ImagesBytes)
               && AnnotationsBlobId.Is(other.AnnotationsBlobId)
               && AnnotationsSha256.Is(other.AnnotationsSha256)
               && Frames.Is(other.Frames)
               && FramesBeyondTolerance.Is(other.FramesBeyondTolerance);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionLedgerChunkData Clone()
    {
        return new VisionLedgerChunkData
        {
            Index = Index,
            FirstFrame = FirstFrame,
            LastFrame = LastFrame,
            Answers = [.. Answers.Select(item => item.Clone())],
            Assurance = Assurance,
            Agreement = Agreement,
            DisputeCause = DisputeCause,
            DisputeOutcome = DisputeOutcome,
            FramesThatDiffer = [.. FramesThatDiffer],
            RepairReason = RepairReason,
            LabelDigest = LabelDigest,
            ImagesBlobId = ImagesBlobId,
            ImagesSha256 = ImagesSha256,
            ImagesBytes = ImagesBytes,
            AnnotationsBlobId = AnnotationsBlobId,
            AnnotationsSha256 = AnnotationsSha256,
            Frames = [.. Frames.Select(item => item.Clone())],
            FramesBeyondTolerance = FramesBeyondTolerance == null ? null : [.. FramesBeyondTolerance]
        };
    }

    #endregion

    #region Properties

    /// <summary>The chunk's index in the plan, from 0: its place in the frame order, and its shard's name.</summary>
    [ToString]
    [MemoryPackOrder(0)]
    public int Index { get; set; }

    /// <summary>Its first frame.</summary>
    [ToString]
    [MemoryPackOrder(1)]
    public int FirstFrame { get; set; }

    /// <summary>Its last frame.</summary>
    [ToString]
    [MemoryPackOrder(2)]
    public int LastFrame { get; set; }

    /// <summary>Every result that came back for it, every round, in the order they were read.</summary>
    [MemoryPackOrder(3)]
    public List<VisionLedgerAnswerData> Answers { get; set; } = [];

    /// <summary>The assurance of its labels (<see cref="VisionRunWords.ASSURANCES"/>); empty for a dispute that stands and a chunk without an answer.</summary>
    [ToString]
    [MemoryPackOrder(4)]
    public string Assurance { get; set; } = "";

    /// <summary>How the copies the settlement rests on agreed: <c>digest</c> or <c>tolerance</c>; empty for one copy, and when nothing settled.</summary>
    [ToString]
    [MemoryPackOrder(5)]
    public string Agreement { get; set; } = "";

    /// <summary>Why it went to three more machines (<see cref="VisionRunWords.DISPUTE_CAUSES"/>); empty when it did not.</summary>
    [ToString]
    [MemoryPackOrder(6)]
    public string DisputeCause { get; set; } = "";

    /// <summary>What they came to (<see cref="VisionRunWords.DISPUTE_OUTCOMES"/>); empty when it did not.</summary>
    [ToString]
    [MemoryPackOrder(7)]
    public string DisputeOutcome { get; set; } = "";

    /// <summary>The frames whose digests differed between its first copies, ascending, for the author's diagnosis.</summary>
    [MemoryPackOrder(8)]
    public List<int> FramesThatDiffer { get; set; } = [];

    /// <summary>Why it went out again in the repair round (<see cref="VisionRunWords.REPAIR_REASONS"/>); empty when it did not.</summary>
    [ToString]
    [MemoryPackOrder(9)]
    public string RepairReason { get; set; } = "";

    /// <summary>The settled package label digest; empty when nothing settled.</summary>
    [MemoryPackOrder(10)]
    public string LabelDigest { get; set; } = "";

    /// <summary>The images archive the dataset takes; the empty id when nothing settled.</summary>
    [MemoryPackOrder(11)]
    public Guid ImagesBlobId { get; set; }

    /// <summary>Its SHA-256; empty when nothing settled.</summary>
    [MemoryPackOrder(12)]
    public string ImagesSha256 { get; set; } = "";

    /// <summary>Its bytes; 0 when nothing settled.</summary>
    [MemoryPackOrder(13)]
    public long ImagesBytes { get; set; }

    /// <summary>The annotations blob of the same answer; the empty id when nothing settled.</summary>
    [MemoryPackOrder(14)]
    public Guid AnnotationsBlobId { get; set; }

    /// <summary>Its SHA-256; empty when nothing settled.</summary>
    [MemoryPackOrder(15)]
    public string AnnotationsSha256 { get; set; } = "";

    /// <summary>Its frames, in frame order.</summary>
    [MemoryPackOrder(16)]
    public List<VisionLedgerFrameData> Frames { get; set; } = [];

    /// <summary>
    /// Of <see cref="FramesThatDiffer"/>, the frames whose rows disagree beyond the tolerance rule between two of
    /// its first copies, ascending: the frames a lie is in, without the honest one-pixel differences of two
    /// platforms. Added in 1.0.1: a ledger of 1.0.0 has none (null).
    /// </summary>
    [MemoryPackOrder(17)]
    public List<int>? FramesBeyondTolerance { get; set; }

    #endregion
}
