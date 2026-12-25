using System.Text.Json;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Settlement;
using OutWit.Controller.Render.Model;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>
/// Adapter of <c>Vision.Preflight</c>: the template's inventory (the text <c>Render.ValidateBlend</c> returns), the
/// manifest and the options, held to the template rules, the manifest's and the options' ranges
/// and, where the server says it, to the room one job has on it (<see cref="VisionStorageRoom"/>). A manifest that is refused is a refusal of the preflight, not a
/// failure of the job; an inventory that is not Render's is.
/// </summary>
internal sealed class WitActivityAdapterVisionPreflight : WitActivityAdapterFunction<WitActivityVisionPreflight>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionPreflight(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task Process(WitActivityVisionPreflight activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var inventory = Inventory(VisionAdapterTools.Text(pool, activity.Inventory, "Inventory"));
        var bytes = await VisionBlobFile.ReadAsync(BlobService, VisionAdapterTools.Blob(pool, activity.Manifest, "Manifest"), File.ReadAllBytes);
        var options = VisionAdapterTools.Options(pool, activity.Options);

        var preflight = VisionPreflightRules.Evaluate(inventory, VisionManifestReader.Read(bytes), options, await VisionStorageRoom.OfAsync(BlobService));
        Logger.LogInformation("Vision.Preflight: runnable {Runnable}, {Refusals} refusal(s), {Warnings} warning(s); {Frames} frame(s) in {Chunks} chunk(s), {Copies} copied",
            preflight.Runnable, preflight.Refusals.Count, preflight.Warnings.Count, preflight.Frames, preflight.Chunks, preflight.CopiesExpected);

        VisionAdapterTools.Set(pool, activity.ReturnReference, preflight);
    }

    /// <summary>The inventory <c>Render.ValidateBlend</c> wrote: its <c>RenderValidateBlendData</c> as JSON.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The inventory.</returns>
    /// <exception cref="InvalidOperationException">The text is not one.</exception>
    public static RenderValidateBlendData Inventory(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<RenderValidateBlendData>(text) ?? throw new InvalidOperationException("The inventory is empty: it is not what Render.ValidateBlend returns.");
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("The inventory is not what Render.ValidateBlend returns.");
        }
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionPreflight CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 3);
        return new WitActivityVisionPreflight
        {
            Inventory = VisionAdapterTools.Reference(parameters, 0, "Inventory"),
            Manifest = VisionAdapterTools.Reference(parameters, 1, "Manifest"),
            Options = VisionAdapterTools.Reference(parameters, 2, "Options")
        };
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
