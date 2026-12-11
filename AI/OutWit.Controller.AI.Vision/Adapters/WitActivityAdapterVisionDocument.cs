using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>
/// What the adapters of the documents written from a run's ledger share: the ledger read from its blob, one document
/// written from it by the model's writer, and uploaded under its file name.
/// </summary>
/// <typeparam name="TActivity">The activity.</typeparam>
internal abstract class WitActivityAdapterVisionDocument<TActivity> : WitActivityAdapterFunction<TActivity>
    where TActivity : WitActivityFunction
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    protected WitActivityAdapterVisionDocument(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected sealed override async Task Process(TActivity activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var ledger = await VisionAdapterTools.LedgerAsync(BlobService, VisionAdapterTools.Blob(pool, LedgerOf(activity), "Ledger"));
        var bytes = Write(ledger);
        Logger.LogInformation("{Activity}: {File}, {Bytes} byte(s)", ActivityName, FileName, bytes.Length);

        VisionAdapterTools.Set(pool, activity.ReturnReference, await BlobService.UploadBytesAsync(bytes, FileName));
    }

    /// <summary>The reference to the ledger the activity was given.</summary>
    /// <param name="activity">The activity.</param>
    /// <returns>The reference.</returns>
    protected abstract IWitReference? LedgerOf(TActivity activity);

    /// <summary>The document, written from the ledger.</summary>
    /// <param name="ledger">The ledger.</param>
    /// <returns>Its bytes.</returns>
    protected abstract byte[] Write(VisionLedgerData ledger);

    #endregion

    #region Properties

    /// <summary>The activity's name, for the log.</summary>
    protected abstract string ActivityName { get; }

    /// <summary>The file name the document is uploaded under.</summary>
    protected abstract string FileName { get; }

    private IWitBlobService BlobService { get; }

    #endregion
}
