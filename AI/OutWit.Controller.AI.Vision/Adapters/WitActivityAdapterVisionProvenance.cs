using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>Adapter of <c>Vision.Provenance</c>: <c>provenance.json</c> (<c>vision-provenance/1</c>), written from the run's ledger by the model's writer.</summary>
internal sealed class WitActivityAdapterVisionProvenance : WitActivityAdapterVisionDocument<WitActivityVisionProvenance>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionProvenance(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, blobService, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override IWitReference? LedgerOf(WitActivityVisionProvenance activity)
    {
        return activity.Ledger;
    }

    /// <inheritdoc />
    protected override byte[] Write(VisionLedgerData ledger)
    {
        return VisionDocumentWriter.Provenance(VisionDocuments.Provenance(ledger));
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionProvenance CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 1);
        return new WitActivityVisionProvenance { Ledger = VisionAdapterTools.Reference(parameters, 0, "Ledger") };
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override string ActivityName => "Vision.Provenance";

    /// <inheritdoc />
    protected override string FileName => VisionDocumentWords.PROVENANCE_FILE;

    #endregion
}
