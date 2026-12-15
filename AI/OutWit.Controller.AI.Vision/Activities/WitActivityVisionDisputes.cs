using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Activities;

/// <summary>
/// Host-side: what the main fan-out, the repair round and the recheck round returned is taken in, and the chunks that
/// go to three more machines are given back: those whose first answers disagree (neither equal digests nor within
/// the tolerance), and those of which a fan-out returned more answers than it asked for. A script without the recheck
/// round (Vision.Scripts 1.0.0) names four arguments, and the round is read as one that sent nothing.
/// </summary>
[Activity("Vision.Disputes")]
[MemoryPackable]
public sealed partial class WitActivityVisionDisputes : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The references it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Chunks, Answers, Repairs, Repaired, Rechecks, Rechecked }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityVisionDisputes activity)
            return false;

        return base.Is(activity, tolerance)
               && Chunks.Check(activity.Chunks)
               && Answers.Check(activity.Answers)
               && Repairs.Check(activity.Repairs)
               && Repaired.Check(activity.Repaired)
               && Rechecks.Check(activity.Rechecks)
               && Rechecked.Check(activity.Rechecked);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityVisionDisputes InnerClone()
    {
        return new WitActivityVisionDisputes
        {
            Chunks = Chunks?.Clone() as IWitReference,
            Answers = Answers?.Clone() as IWitReference,
            Repairs = Repairs?.Clone() as IWitReference,
            Repaired = Repaired?.Clone() as IWitReference,
            Rechecks = Rechecks?.Clone() as IWitReference,
            Rechecked = Rechecked?.Clone() as IWitReference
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

    /// <summary>Reference to the 'Rechecks' argument of the activity: the chunks the recheck round sent; null for a script without it.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Rechecks { get; init; }

    /// <summary>Reference to the 'Rechecked' argument of the activity: what it returned; null for a script without it.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Rechecked { get; init; }

    #endregion
}
