using OutWit.Common.Abstract;
using OutWit.Common.Values;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Attributes;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>The rig's stand-in of <c>Render.ValidateBlend</c>: the same argument, the same return, no Blender.</summary>
[Activity("Rig.ValidateBlend")]
public sealed class WitActivityRigValidateBlend : WitActivityFunction
{
    #region Functions

    /// <summary>The activity as a script names it.</summary>
    /// <returns>The reference it is given.</returns>
    protected override string InnerString()
    {
        return $"{Blend}";
    }

    #endregion

    #region Model Base

    /// <inheritdoc />
    public override bool Is(ModelBase modelBase, double tolerance = DEFAULT_TOLERANCE)
    {
        return modelBase is WitActivityRigValidateBlend activity
               && base.Is(activity, tolerance)
               && Blend.Check(activity.Blend);
    }

    /// <inheritdoc />
    protected override WitActivityRigValidateBlend InnerClone()
    {
        return new WitActivityRigValidateBlend { Blend = Blend?.Clone() as IWitReference };
    }

    #endregion

    #region Properties

    /// <summary>Reference to the template's blob, which the rig does not open.</summary>
    public IWitReference? Blend { get; init; }

    #endregion
}
