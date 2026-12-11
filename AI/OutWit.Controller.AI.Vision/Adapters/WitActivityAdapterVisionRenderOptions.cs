using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>
/// Adapter of <c>Vision.RenderOptions</c>: the manifest is read and held, the options held and resolved, and the
/// Render options a run sends are made of them (<see cref="VisionRunOptions.RenderOptionsOf"/>). A run whose manifest
/// or options are refused fails here, before anything is sent.
/// </summary>
internal sealed class WitActivityAdapterVisionRenderOptions : WitActivityAdapterFunction<WitActivityVisionRenderOptions>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionRenderOptions(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task Process(WitActivityVisionRenderOptions activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var (manifest, _) = await VisionAdapterTools.ManifestAsync(BlobService, VisionAdapterTools.Blob(pool, activity.Manifest, "Manifest"));
        var resolved = VisionRunOptions.Runnable(VisionAdapterTools.Options(pool, activity.Options));
        var render = VisionRunOptions.RenderOptionsOf(resolved);
        Logger.LogInformation("Vision.RenderOptions: {Categories} categor(ies), {Instances} instance(s); frames {First}..{Last} in chunks of {BatchSize}, sampling rate {Rate}",
            manifest.Categories.Count, manifest.Instances.Count, resolved.FirstFrame, resolved.LastFrame, resolved.BatchSize, resolved.SamplingRate);

        VisionAdapterTools.Set(pool, activity.ReturnReference, render);
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionRenderOptions CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 2);
        return new WitActivityVisionRenderOptions
        {
            Manifest = VisionAdapterTools.Reference(parameters, 0, "Manifest"),
            Options = VisionAdapterTools.Reference(parameters, 1, "Options")
        };
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
