using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>Adapter of <c>Vision.Samples</c>: <c>samples.jsonl</c> (<c>vision-samples/1</c>), one line a frame of the range, written from the run's ledger by the model's writer.</summary>
internal sealed class WitActivityAdapterVisionSamples : WitActivityAdapterVisionDocument<WitActivityVisionSamples>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionSamples(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, blobService, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override IWitReference? LedgerOf(WitActivityVisionSamples activity)
    {
        return activity.Ledger;
    }

    /// <inheritdoc />
    protected override byte[] Write(VisionLedgerData ledger)
    {
        return VisionDocumentWriter.Samples(VisionDocuments.Samples(ledger));
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionSamples CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 1);
        return new WitActivityVisionSamples { Ledger = VisionAdapterTools.Reference(parameters, 0, "Ledger") };
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override string ActivityName => "Vision.Samples";

    /// <inheritdoc />
    protected override string FileName => VisionDocumentWords.SAMPLES_FILE;

    #endregion
}
