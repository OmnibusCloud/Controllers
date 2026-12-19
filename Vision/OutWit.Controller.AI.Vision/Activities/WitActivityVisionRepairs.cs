using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Activities;

/// <summary>
/// Host-side: what the main fan-out returned is taken in, and the chunks that go out once more, to two machines,
/// are given back: those without an answer the host takes (a node's fault, a refused result, no result), and the
/// sampled ones of which fewer than two answers were taken.
/// </summary>
[Activity("Vision.Repairs")]
[MemoryPackable]
public sealed partial class WitActivityVisionRepairs : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The references it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Chunks, Answers, Rate }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityVisionRepairs activity)
            return false;

        return base.Is(activity, tolerance)
               && Chunks.Check(activity.Chunks)
               && Answers.Check(activity.Answers)
               && Rate.Check(activity.Rate);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityVisionRepairs InnerClone()
    {
        return new WitActivityVisionRepairs
        {
            Chunks = Chunks?.Clone() as IWitReference,
            Answers = Answers?.Clone() as IWitReference,
            Rate = Rate?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Chunks' argument of the activity: the chunks the main fan-out sent: a <c>RenderTaskBatchCollection</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Chunks { get; init; }

    /// <summary>Reference to the 'Answers' argument of the activity: what it returned: a <c>VisionAnswerCollection</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Answers { get; init; }

    /// <summary>Reference to the 'Rate' argument of the activity: the sampling rate it ran under.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Rate { get; init; }

    #endregion
}
