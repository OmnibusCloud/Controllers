using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>Adapter of <c>Vision.LastFrame</c>: the last frame of the options as the run uses them.</summary>
internal sealed class WitActivityAdapterVisionLastFrame : WitActivityAdapterFunction<WitActivityVisionLastFrame>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionLastFrame(IWitProcessingManager processingManager, ILogger logger)
        : base(processingManager, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override Task Process(WitActivityVisionLastFrame activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        VisionAdapterTools.Set(pool, activity.ReturnReference, VisionRunOptions.Runnable(VisionAdapterTools.Options(pool, activity.Options)).LastFrame);
        return Task.CompletedTask;
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionLastFrame CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 1);
        return new WitActivityVisionLastFrame { Options = VisionAdapterTools.Reference(parameters, 0, "Options") };
    }

    #endregion
}
