using Microsoft.Extensions.Logging;
using OutWit.Controller.Render.Activities;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Adapters;

/// <summary>
/// <c>Render.FrameBatch.Annotated</c>: a chunk rendered in Cycles and labelled on the node
/// (<see cref="RenderAnnotator"/>), returned as a <see cref="RenderAnnotatedBatchData"/>. Its benchmark,
/// its work estimate and so its allocation are those of <c>Render.FrameBatch.Cycles</c>: labelling adds tens
/// of milliseconds a frame to seconds of render. The task's engine is not checked: the activity renders in
/// Cycles whatever the options say.
/// </summary>
internal sealed class WitActivityAdapterRenderFrameBatchAnnotated : WitActivityAdapterRenderFrameBatchBase<WitActivityRenderFrameBatchAnnotated>
{
    #region Constructors

    public WitActivityAdapterRenderFrameBatchAnnotated(
        IWitProcessingManager processingManager,
        IWitBlobService blobService,
        IWitTempStorage tempStorage,
        ILogger logger)
        : base(processingManager, blobService, tempStorage, logger)
    {
    }

    #endregion

    #region Functions

    protected override RenderEngine BenchmarkEngine => RenderEngine.Cycles;

    protected override bool RequiresMatchingTaskEngine => false;

    protected override async Task Process(
        WitActivityRenderFrameBatchAnnotated activity,
        IWitVariablesCollection pool,
        IWitActivityStatus? activityStatus,
        WitProcessingStatus status)
    {
        if (!pool.TryGetValue(activity.Task, out RenderTaskBatchData? batch) || batch == null)
            throw new InvalidOperationException($"Failed to get RenderTaskBatch parameter for {RenderAnnotator.LOG_PREFIX}.");

        ProcessingManager.ThrowIfCancellationRequested(status.JobId);
        var cancellationToken = ProcessingManager.CancellationToken(status.JobId);

        var annotator = new RenderAnnotator(BlobService, TempStorage, Logger, GetBlenderRunner);
        var result = await annotator.AnnotateAsync(batch, status.JobId, cancellationToken);

        if (!pool.TrySetValue(activity.ReturnReference, result))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}' for {RenderAnnotator.LOG_PREFIX}.");
    }

    #endregion
}
