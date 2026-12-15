using Microsoft.Extensions.Logging;
using OutWit.Controller.Render.Activities;
using OutWit.Controller.Render.Annotations;
using OutWit.Controller.Render.Model;
using OutWit.Controller.Render.Utils;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Render.Adapters;

/// <summary>
/// <c>Render.FrameBatch.Annotated</c>: a chunk rendered in Cycles and labelled on the node
/// (<see cref="RenderAnnotator"/>), returned as a <see cref="RenderAnnotatedBatchData"/>. Its work estimate is
/// that of <c>Render.FrameBatch.Cycles</c>, in pixel-samples; its benchmark is its own
/// (<see cref="RenderAnnotatedBenchmark"/>): a whole chunk, render and labels, on the device the activity takes.
/// The task's engine is not checked: the activity renders in Cycles whatever the options say.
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

    protected override string FrameBenchmarkDatasetId => RenderAnnotatedBenchmark.DATASET_ID;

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

        var annotator = new RenderAnnotator(BlobService, TempStorage, Logger, GetBlender);
        var result = await annotator.AnnotateAsync(batch, status.JobId, cancellationToken);

        if (!pool.TrySetValue(activity.ReturnReference, result))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}' for {RenderAnnotator.LOG_PREFIX}.");
    }

    #endregion

    #region Benchmarking

    public override async Task<IWitBenchmarkResult> RunBenchmark(IWitBenchmarkOptions? options, CancellationToken cancellationToken)
    {
        var runner = GetBlenderRunner();
        if (!runner.IsAvailable)
            return RenderBenchmarkHelper.CreateUnavailableResult(RenderBenchmarkHelper.FRAME_UNIT, FrameBenchmarkDatasetId);

        var result = await RenderAnnotatedBenchmark.MeasureAsync(GetBlender(), TempStorage, options, Logger, cancellationToken);

        Logger.LogInformation(
            "{ActivityName} benchmark: {Rate:F0} {Unit} ({Frames} frames rendered and labelled in {Elapsed})",
            RenderAnnotator.LOG_PREFIX, result.Rate, result.Unit, result.Iterations, result.Elapsed);

        return result;
    }

    #endregion

    #region Tools

    private BlenderCall GetBlender()
    {
        var runner = GetBlenderRunner();
        return (args, cancellationToken) => runner.Process.RunAsync(args, cancellationToken);
    }

    #endregion
}
