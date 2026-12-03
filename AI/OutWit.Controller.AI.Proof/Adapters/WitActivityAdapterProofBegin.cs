using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.Begin</c> on the host: the run's ledger, with the set and the options and nothing else yet.</summary>
internal sealed class WitActivityAdapterProofBegin : WitActivityAdapterProofHost<WitActivityProofBegin>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofBegin(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task RunAsync(WitActivityProofBegin activity, IWitVariablesCollection pool, ProofHostCall call)
    {
        var ledger = ProofLedger.Begin(ProofAdapterTools.Blob(pool, activity.Items, "Items"), ProofAdapterTools.Options(pool, activity.Options), call.Blobs);
        Return(activity, pool, await ledger.StoreAsync(call.Folder));
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the item set and the options.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofBegin CreateActivity(IWitParameter[] parameters)
    {
        var references = ProofAdapterTools.References(parameters, Logger, "Items", "Options");
        return new WitActivityProofBegin { Items = references[0], Options = references[1] };
    }

    #endregion
}
