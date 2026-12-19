using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>
/// Adapter of <c>Vision.Disputes</c>: the main fan-out, the repair round and the recheck round are read as the
/// settlement reads them, and the chunks of the plan that go to three more machines are given back
/// (<see cref="VisionSettlement.Disputes"/>). A call of four arguments (Vision.Scripts 1.0.0) has no recheck round.
/// </summary>
internal sealed class WitActivityAdapterVisionDisputes : WitActivityAdapterFunction<WitActivityVisionDisputes>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionDisputes(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task Process(WitActivityVisionDisputes activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var plan = new VisionPlan(VisionAdapterTools.Chunks(pool, activity.Chunks, "Chunks"));
        var cancellation = ProcessingManager.CancellationToken(status.JobId);
        var context = new VisionIntakeContext(BlobService);

        var main = await VisionSettlement.ReadMainAsync(plan, VisionAdapterTools.Answers(pool, activity.Answers, "Answers"), context, cancellation);
        var repair = await VisionSettlement.ReadRepairAsync(plan, VisionAdapterTools.Chunks(pool, activity.Repairs, "Repairs"),
            VisionAdapterTools.Answers(pool, activity.Repaired, "Repaired"), context, cancellation);
        var recheck = await VisionAdapterTools.RecheckAsync(plan, pool, activity.Rechecks, activity.Rechecked, context, cancellation);
        var disputes = VisionSettlement.Disputes(main, repair, recheck);
        Logger.LogInformation("Vision.Disputes: {Disputes} of {Chunks} chunk(s) go to three more machines", disputes.Count, plan.Chunks.Count);
        VisionAdapterTools.LogReads(Logger, "Vision.Disputes", context.Reads);

        if (!VisionAdapterTools.TrySetList<RenderTaskBatchData?>(pool, activity.ReturnReference, disputes.Select(chunk => plan.Chunks[chunk])))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionDisputes CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 4, 6);
        return new WitActivityVisionDisputes
        {
            Chunks = VisionAdapterTools.Reference(parameters, 0, "Chunks"),
            Answers = VisionAdapterTools.Reference(parameters, 1, "Answers"),
            Repairs = VisionAdapterTools.Reference(parameters, 2, "Repairs"),
            Repaired = VisionAdapterTools.Reference(parameters, 3, "Repaired"),
            Rechecks = parameters.Length > 4 ? VisionAdapterTools.Reference(parameters, 4, "Rechecks") : null,
            Rechecked = parameters.Length > 5 ? VisionAdapterTools.Reference(parameters, 5, "Rechecked") : null
        };
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
