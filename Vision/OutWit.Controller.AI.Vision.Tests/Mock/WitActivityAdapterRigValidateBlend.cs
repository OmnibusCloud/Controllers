using Microsoft.Extensions.Logging;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// Adapter of the rig's <c>Rig.ValidateBlend</c>: it says of the template what the scenario says
/// (<see cref="VisionRigScenario.Inventory"/>), as <c>Render.ValidateBlend</c> writes it.
/// </summary>
internal sealed class WitActivityAdapterRigValidateBlend : WitActivityAdapterFunction<WitActivityRigValidateBlend>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterRigValidateBlend(IWitProcessingManager processingManager, ILogger logger)
        : base(processingManager, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override Task Process(WitActivityRigValidateBlend activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        return pool.TrySetValue(activity.ReturnReference, VisionRigScenario.Current.Inventory)
            ? Task.CompletedTask
            : throw new InvalidOperationException("The rig's inventory has no variable.");
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityRigValidateBlend CreateActivity(IWitParameter[] parameters)
    {
        return new WitActivityRigValidateBlend { Blend = parameters.Single() as IWitReference };
    }

    #endregion
}
