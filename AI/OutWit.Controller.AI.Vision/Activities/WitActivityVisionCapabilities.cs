using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Activities;

/// <summary>
/// Host-side: what a lab can know before a run, as a JSON document blob (<c>vision-capabilities/1</c>): the
/// engines, the ceilings, the defaults, the tolerance, every word and the EXR reader.
/// </summary>
[Activity("Vision.Capabilities")]
[MemoryPackable]
public sealed partial class WitActivityVisionCapabilities : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The references it is given.</returns>
    protected override string InnerString()
    {
        return "Vision.Capabilities";
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        return modelBase is WitActivityVisionCapabilities activity && base.Is(activity, tolerance);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityVisionCapabilities InnerClone()
    {
        return new WitActivityVisionCapabilities();
    }

    #endregion
}
