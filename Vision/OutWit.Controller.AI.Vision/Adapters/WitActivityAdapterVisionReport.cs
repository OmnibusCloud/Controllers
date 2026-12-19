using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Vision.Activities;
using OutWit.Controller.AI.Vision.Model;
using OutWit.Controller.AI.Vision.Model.Ledger;
using OutWit.Controller.AI.Vision.Model.Writing;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Adapters;

/// <summary>Adapter of <c>Vision.Report</c>: <c>report.json</c> (<c>vision-report/1</c>), with the alarms, written from the run's ledger by the model's writer.</summary>
internal sealed class WitActivityAdapterVisionReport : WitActivityAdapterVisionDocument<WitActivityVisionReport>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The engine's processing manager.</param>
    /// <param name="blobService">The blob service.</param>
    /// <param name="logger">The logger.</param>
    public WitActivityAdapterVisionReport(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, blobService, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override IWitReference? LedgerOf(WitActivityVisionReport activity)
    {
        return activity.Ledger;
    }

    /// <inheritdoc />
    protected override byte[] Write(VisionLedgerData ledger)
    {
        return VisionDocumentWriter.Report(VisionDocuments.Report(ledger));
    }

    #endregion

    #region Parsing

    /// <inheritdoc />
    protected override WitActivityVisionReport CreateActivity(IWitParameter[] parameters)
    {
        VisionAdapterTools.Expect(parameters, 1);
        return new WitActivityVisionReport { Ledger = VisionAdapterTools.Reference(parameters, 0, "Ledger") };
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override string ActivityName => "Vision.Report";

    /// <inheritdoc />
    protected override string FileName => VisionDocumentWords.REPORT_FILE;

    #endregion
}
