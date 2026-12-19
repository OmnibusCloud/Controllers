using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>
/// Adapter of <c>Vision.Repairs</c>: the main fan-out is read as the settlement reads it, and the chunks of the plan
/// that go out once more, to two machines, are given back (<see cref="VisionSettlement.Repairs"/>).
/// </summary>
internal sealed class WitActivityAdapterVisionRepairs : WitActivityAdapterFunction<WitActivityVisionRepairs>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionRepairs(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task Process(WitActivityVisionRepairs activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var plan = new VisionPlan(VisionAdapterTools.Chunks(pool, activity.Chunks, "Chunks"));
        var rate = VisionAdapterTools.Rate(pool, activity.Rate);
        var cancellation = ProcessingManager.CancellationToken(status.JobId);

        var context = new VisionIntakeContext(BlobService);
        var main = await VisionSettlement.ReadMainAsync(plan, VisionAdapterTools.Answers(pool, activity.Answers, "Answers"), context, cancellation);
        var repairs = VisionSettlement.Repairs(main, rate);
        Logger.LogInformation("Vision.Repairs: {Repairs} of {Chunks} chunk(s) go out once more, to two machines; {Refused} result(s) refused, {Faults} node fault(s)",
            repairs.Count, plan.Chunks.Count, main.Rejected.Count, main.Faults.Count);
        VisionAdapterTools.LogReads(Logger, "Vision.Repairs", context.Reads);

        if (!VisionAdapterTools.TrySetList<RenderTaskBatchData?>(pool, activity.ReturnReference, repairs.Select(chunk => plan.Chunks[chunk])))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionRepairs CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 3);
        return new WitActivityVisionRepairs
        {
            Chunks = VisionAdapterTools.Reference(parameters, 0, "Chunks"),
            Answers = VisionAdapterTools.Reference(parameters, 1, "Answers"),
            Rate = VisionAdapterTools.Reference(parameters, 2, "Rate")
        };
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
