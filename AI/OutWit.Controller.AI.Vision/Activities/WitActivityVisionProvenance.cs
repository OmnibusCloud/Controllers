using MemoryPack;
using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Activities;

/// <summary>
/// Host-side: <c>provenance.json</c> (<c>vision-provenance/1</c>): the versions, the digests of the template and
/// the manifest, the options and the Render options as resolved.
/// </summary>
[Activity("Vision.Provenance")]
[MemoryPackable]
public sealed partial class WitActivityVisionProvenance : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The references it is given.</returns>
    protected override string InnerString()
    {
        return string.Join(", ", new object?[] { Ledger }.OfType<object>());
    }

    #endregion

    #region Model Base

    /// <summary>Value comparison with another model: the same type and equal fields (the OutWit model paradigm).</summary>
    /// <param name="modelBase">The model to compare with.</param>
    /// <param name="tolerance">Tolerance for floating-point fields.</param>
    /// <returns>True when the models are equal by value.</returns>
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        if (modelBase is not WitActivityVisionProvenance activity)
            return false;

        return base.Is(activity, tolerance)
               && Ledger.Check(activity.Ledger);
    }

    /// <summary>Deep copy of the activity's own part.</summary>
    /// <returns>The copy.</returns>
    protected override WitActivityVisionProvenance InnerClone()
    {
        return new WitActivityVisionProvenance
        {
            Ledger = Ledger?.Clone() as IWitReference
        };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the 'Ledger' argument of the activity: the run's ledger, as <c>Vision.Settle</c> wrote it.</summary>
    [MemoryPackAllowSerialize]
    public IWitReference? Ledger { get; init; }

    #endregion
}
