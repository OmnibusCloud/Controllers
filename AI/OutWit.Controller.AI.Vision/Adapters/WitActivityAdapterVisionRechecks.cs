using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>
/// Adapter of <c>Vision.Rechecks</c>: the main fan-out and the repair round are read as the settlement reads them,
/// and when their first answers send a chunk to a dispute, the chunks of the plan that rest on one answer are given
/// back, to go out once more to two machines (<see cref="VisionSettlement.Rechecks"/>).
/// </summary>
internal sealed class WitActivityAdapterVisionRechecks : WitActivityAdapterFunction<WitActivityVisionRechecks>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionRechecks(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task Process(WitActivityVisionRechecks activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var plan = new VisionPlan(VisionAdapterTools.Chunks(pool, activity.Chunks, "Chunks"));
        var cancellation = ProcessingManager.CancellationToken(status.JobId);
        var context = new VisionIntakeContext(BlobService);

        var main = await VisionSettlement.ReadMainAsync(plan, VisionAdapterTools.Answers(pool, activity.Answers, "Answers"), context, cancellation);
        var repair = await VisionSettlement.ReadRepairAsync(plan, VisionAdapterTools.Chunks(pool, activity.Repairs, "Repairs"),
            VisionAdapterTools.Answers(pool, activity.Repaired, "Repaired"), context, cancellation);
        var (rechecks, reason) = VisionSettlement.Rechecks(main, repair);
        Logger.LogInformation("Vision.Rechecks: {Rechecks} of {Chunks} chunk(s) that rest on one answer go out once more, to two machines; reason {Reason}",
            rechecks.Count, plan.Chunks.Count, reason ?? "none");
        VisionAdapterTools.LogReads(Logger, "Vision.Rechecks", context.Reads);

        if (!VisionAdapterTools.TrySetList<RenderTaskBatchData?>(pool, activity.ReturnReference, rechecks.Select(chunk => plan.Chunks[chunk])))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionRechecks CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 4);
        return new WitActivityVisionRechecks
        {
            Chunks = VisionAdapterTools.Reference(parameters, 0, "Chunks"),
            Answers = VisionAdapterTools.Reference(parameters, 1, "Answers"),
            Repairs = VisionAdapterTools.Reference(parameters, 2, "Repairs"),
            Repaired = VisionAdapterTools.Reference(parameters, 3, "Repaired")
        };
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
