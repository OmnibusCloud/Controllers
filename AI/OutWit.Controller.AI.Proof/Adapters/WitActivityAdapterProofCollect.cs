using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.Collect</c> on the host: one document of a settled run, as the blob it was stored as.</summary>
internal sealed class WitActivityAdapterProofCollect : WitActivityAdapterProofHost<WitActivityProofCollect>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofCollect(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task RunAsync(WitActivityProofCollect activity, IWitVariablesCollection pool, ProofHostCall call)
    {
        var word = ProofAdapterTools.Word(pool, activity.Document, ProofRunDocuments.ALL, "Document");
        var document = (await ProofLedger.OpenAsync(ProofAdapterTools.Blob(pool, activity.Run, "Run"), call.Blobs)).Document(word);

        Logger.LogInformation("Proof.Collect: {Document}: {Bytes} bytes, SHA-256 {Sha256}", word, document.Bytes, document.Sha256);
        Return(activity, pool, document.BlobId);
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the ledger and the document's word.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofCollect CreateActivity(IWitParameter[] parameters)
    {
        var (word, references) = ProofAdapterTools.Worded(parameters, Logger, 1, "Run", "Document");
        return new WitActivityProofCollect { Run = references[0], Document = word };
    }

    #endregion
}
