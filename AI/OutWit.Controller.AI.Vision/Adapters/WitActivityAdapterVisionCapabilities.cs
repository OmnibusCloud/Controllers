using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>Adapter of <c>Vision.Capabilities</c>: the controller's capabilities (<c>vision-capabilities/1</c>) as a blob.</summary>
internal sealed class WitActivityAdapterVisionCapabilities : WitActivityAdapterFunction<WitActivityVisionCapabilities>
{
    #region Constants

    /// <summary>The name the document is uploaded under.</summary>
    public const string FILE = "vision-capabilities.json";

    #endregion

    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionCapabilities(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task Process(WitActivityVisionCapabilities activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        VisionAdapterTools.Set(pool, activity.ReturnReference, await BlobService.UploadBytesAsync(VisionCapabilitiesWriter.Write(ControllerBuildInfo.VERSION), FILE));
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionCapabilities CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 0);
        return new WitActivityVisionCapabilities();
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
