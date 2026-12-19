using OutWit.Common.Abstract;
using OutWit.Common.Attributes;
using OutWit.Common.Collections;
using OutWit.Common.Values;

namespace OutWit.Controller.AI.Vision.Model.Writing;

/// <summary>
/// One chunk that went to three more machines (<c>vision-integrity/2</c>): its index and frame range,
/// why, the frames whose digests differed between its first copies and those of them whose rows
/// disagree beyond the tolerance rule, the copies of each round and how many of the dispute's agreed,
/// and the outcome. A host-side value: it never travels.
/// </summary>
public sealed class VisionDisputeData : ModelBase
{
    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal members (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point members.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not VisionDisputeData other)
            return false;

        return Chunk.Is(other.Chunk)
               && FirstFrame.Is(other.FirstFrame)
               && LastFrame.Is(other.LastFrame)
               && Cause.Is(other.Cause)
               && FramesThatDiffer.Is(other.FramesThatDiffer)
               && FramesBeyondTolerance.Is(other.FramesBeyondTolerance)
               && FirstCopies.Is(other.FirstCopies)
               && Copies.Is(other.Copies)
               && Agreeing.Is(other.Agreeing)
               && Outcome.Is(other.Outcome);
    }

    /// <summary>Deep copy.</summary>
    /// <returns>The copy.</returns>
    public override VisionDisputeData Clone()
    {
        return new VisionDisputeData
        {
            Chunk = Chunk,
            FirstFrame = FirstFrame,
            LastFrame = LastFrame,
            Cause = Cause,
            FramesThatDiffer = [.. FramesThatDiffer],
            FramesBeyondTolerance = [.. FramesBeyondTolerance],
            FirstCopies = FirstCopies,
            Copies = Copies,
            Agreeing = Agreeing,
            Outcome = Outcome
        };
    }

    #endregion

    #region Properties

    /// <summary><c>chunk</c>: its index in the plan.</summary>
    [ToString]
    public int Chunk { get; init; }

    /// <summary><c>first_frame</c>.</summary>
    [ToString]
    public int FirstFrame { get; init; }

    /// <summary><c>last_frame</c>.</summary>
    [ToString]
    public int LastFrame { get; init; }

    /// <summary><c>cause</c>: one of <see cref="VisionRunWords.DISPUTE_CAUSES"/>.</summary>
    [ToString]
    public string Cause { get; init; } = "";

    /// <summary><c>frames_that_differ</c>: the frames whose digests differed between its first copies.</summary>
    public List<int> FramesThatDiffer { get; init; } = [];

    /// <summary>
    /// <c>frames_beyond_tolerance</c>: of those, the frames whose rows disagree beyond the tolerance rule between
    /// two of its first copies; the honest one-pixel differences of two platforms stay out of it.
    /// </summary>
    public List<int> FramesBeyondTolerance { get; init; } = [];

    /// <summary><c>first_copies</c>: the taken answers of the render, the repair round and the recheck round.</summary>
    public int FirstCopies { get; init; }

    /// <summary><c>copies</c>: the taken answers of the dispute round.</summary>
    public int Copies { get; init; }

    /// <summary><c>agreeing</c>: the most of those whose labels are one answer's.</summary>
    public int Agreeing { get; init; }

    /// <summary><c>outcome</c>: one of <see cref="VisionRunWords.DISPUTE_OUTCOMES"/>.</summary>
    [ToString]
    public string Outcome { get; init; } = "";

    #endregion
}
