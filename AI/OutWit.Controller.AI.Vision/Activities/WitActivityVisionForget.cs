using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Activities;

/// <summary>
/// Host-side: empties a collection of what the nodes returned, once the documents are written. The submitter of a
/// finished job can read its variables, and a fan-out's results lie there in the order the platform kept them,
/// one machine's after another's. The call is assigned back to the variable it is given.
/// </summary>
[Activity("Vision.Forget")]
[MemoryPackable]
public sealed partial class WitActivityVisionForget : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The references it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Answers }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityVisionForget activity)
            return false;

        return base.Is(activity, tolerance)
               && Answers.Check(activity.Answers);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityVisionForget InnerClone()
    {
        return new WitActivityVisionForget
        {
            Answers = Answers?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Answers' argument of the activity: the collection to empty: a <c>VisionAnswerCollection</c>.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Answers { get; init; }

    #endregion
}
