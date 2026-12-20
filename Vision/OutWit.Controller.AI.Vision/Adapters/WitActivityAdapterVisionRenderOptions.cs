using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>
/// Adapter of <c>Vision.RenderOptions</c>: the manifest is read and held, the options held and resolved, and the
/// Render options a run sends are made of them (<see cref="VisionRunOptions.RenderOptionsOf"/>). A run whose manifest
/// or options are refused fails here, before anything is sent. A call that gives the template's inventory and its scene
/// (Vision.Scripts 1.0.2) is held to the template as well (<see cref="VisionRunTemplate.Hold"/>): what the preflight
/// refuses, what Render says blocks the render, and what the server has no room for end the run here too, and what the
/// preflight and Render warn of goes to the log. A call of two arguments is held as before.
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
        if (activity.Scene != null)
            VisionRunTemplate.HoldPacked(VisionAdapterTools.Scene(pool, activity.Scene));
        if (activity.Inventory != null)
            await HoldTemplateAsync(activity.Inventory, manifest, VisionAdapterTools.Options(pool, activity.Options), pool);

        var render = VisionRunOptions.RenderOptionsOf(resolved);
        Logger.LogInformation("Vision.RenderOptions: {Categories} categor(ies), {Instances} instance(s); frames {First}..{Last} in chunks of {BatchSize}, sampling rate {Rate}",
            manifest.Categories.Count, manifest.Instances.Count, resolved.FirstFrame, resolved.LastFrame, resolved.BatchSize, resolved.SamplingRate);

        VisionAdapterTools.Set(pool, activity.ReturnReference, render);
    }

    private async Task HoldTemplateAsync(IWitReference reference, VisionManifestData manifest, VisionOptionsData options, IWitVariablesCollection pool)
    {
        var inventory = WitActivityAdapterVisionPreflight.Inventory(VisionAdapterTools.Text(pool, reference, "Inventory"));
        foreach (var warning in VisionRunTemplate.Hold(inventory, manifest, options, await VisionStorageRoom.OfAsync(BlobService)))
            Logger.LogWarning("Vision.RenderOptions: {Warning}", warning);
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionRenderOptions CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 2, 4);
        return new WitActivityVisionRenderOptions
        {
            Manifest = VisionAdapterTools.Reference(parameters, 0, "Manifest"),
            Options = VisionAdapterTools.Reference(parameters, 1, "Options"),
            Inventory = parameters.Length == 4 ? VisionAdapterTools.Reference(parameters, 2, "Inventory") : null,
            Scene = parameters.Length == 4 ? VisionAdapterTools.Reference(parameters, 3, "Scene") : null
        };
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
