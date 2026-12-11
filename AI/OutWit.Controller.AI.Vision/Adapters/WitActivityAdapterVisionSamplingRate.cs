using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>Adapter of <c>Vision.SamplingRate</c>: the sampling rate of the options as the run uses them (a preview's is 0).</summary>
internal sealed class WitActivityAdapterVisionSamplingRate : WitActivityAdapterFunction<WitActivityVisionSamplingRate>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionSamplingRate(IWitProcessingManager processingManager, ILogger logger)
        : base(processingManager, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override Task Process(WitActivityVisionSamplingRate activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        VisionAdapterTools.Set(pool, activity.ReturnReference, VisionRunOptions.Runnable(VisionAdapterTools.Options(pool, activity.Options)).SamplingRate);
        return Task.CompletedTask;
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionSamplingRate CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 1);
        return new WitActivityVisionSamplingRate { Options = VisionAdapterTools.Reference(parameters, 0, "Options") };
    }

    #endregion
}
