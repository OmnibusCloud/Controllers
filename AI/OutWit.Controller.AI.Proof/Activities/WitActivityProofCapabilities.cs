using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;

namespace OutWit.Controller.AI.Proof.Activities;

/// <summary>
/// Host-side: the capabilities document (<c>proof-capabilities/1</c>) as a blob: everything a form needs
/// without a run, and the pool in totals when the host can say them. It asks no machine anything and names
/// none.
/// </summary>
[Activity("Proof.Capabilities")]
[MemoryPackable]
public sealed partial class WitActivityProofCapabilities : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>Its name.</returns>
    protected override string InnerString()
    {
        return "Proof.Capabilities";
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        return modelBase is WitActivityProofCapabilities activity && base.Is(activity, tolerance);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityProofCapabilities InnerClone()
    {
        return new WitActivityProofCapabilities();
    }

    #endregion
}
