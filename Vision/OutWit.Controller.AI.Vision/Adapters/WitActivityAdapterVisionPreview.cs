using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>Adapter of <c>Vision.Preview</c>: the options of a preview of a run (<see cref="VisionRunOptions.Preview"/>).</summary>
internal sealed class WitActivityAdapterVisionPreview : WitActivityAdapterFunction<WitActivityVisionPreview>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionPreview(IWitProcessingManager processingManager, ILogger logger)
        : base(processingManager, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override Task Process(WitActivityVisionPreview activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var preview = VisionRunOptions.Preview(VisionAdapterTools.Options(pool, activity.Options));
        Logger.LogInformation("Vision.Preview: frames {First}..{Last} in chunks of {BatchSize}, without copies", preview.FirstFrame, preview.LastFrame, preview.BatchSize);

        VisionAdapterTools.Set(pool, activity.ReturnReference, preview);
        return Task.CompletedTask;
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionPreview CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 1);
        return new WitActivityVisionPreview { Options = VisionAdapterTools.Reference(parameters, 0, "Options") };
    }

    #endregion
}
