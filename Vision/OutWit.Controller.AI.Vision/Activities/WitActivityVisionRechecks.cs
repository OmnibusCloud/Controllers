using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Activities;

/// <summary>
/// Host-side: what the main fan-out and the repair round returned is taken in, and when their first answers send a
/// chunk to a dispute (a lie the dispute round counts, or a surplus), the chunks that go out once more, to two
/// machines, are given back: every chunk whose first answers agree but rest on one machine's answer. So a caught
/// liar leaves no unchecked chunk. Without such a dispute nothing goes out.
/// </summary>
[Activity("Vision.Rechecks")]
[MemoryPackable]
public sealed partial class WitActivityVisionRechecks : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The references it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Chunks, Answers, Repairs, Repaired }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityVisionRechecks activity)
            return false;

        return base.Is(activity, tolerance)
               && Chunks.Check(activity.Chunks)
               && Answers.Check(activity.Answers)
               && Repairs.Check(activity.Repairs)
               && Repaired.Check(activity.Repaired);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityVisionRechecks InnerClone()
    {
        return new WitActivityVisionRechecks
        {
            Chunks = Chunks?.Clone() as IWitReference,
            Answers = Answers?.Clone() as IWitReference,
            Repairs = Repairs?.Clone() as IWitReference,
            Repaired = Repaired?.Clone() as IWitReference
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

    /// <summary>Reference to the 'Repairs' argument of the activity: the chunks the repair round sent.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Repairs { get; init; }

    /// <summary>Reference to the 'Repaired' argument of the activity: what it returned.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Repaired { get; init; }

    #endregion
}
