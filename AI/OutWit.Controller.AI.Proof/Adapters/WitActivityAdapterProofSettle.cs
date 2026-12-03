using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Settlement;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.Settle</c> on the host: the run's documents, written from its ledger, held to each other and stored.</summary>
internal sealed class WitActivityAdapterProofSettle : WitActivityAdapterProofHost<WitActivityProofSettle>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofSettle(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task RunAsync(WitActivityProofSettle activity, IWitVariablesCollection pool, ProofHostCall call)
    {
        Return(activity, pool, await ProofSettle.RunAsync(ProofAdapterTools.Blob(pool, activity.Run, "Run"), call));
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the ledger.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofSettle CreateActivity(IWitParameter[] parameters)
    {
        return new WitActivityProofSettle { Run = ProofAdapterTools.References(parameters, Logger, "Run")[0] };
    }

    #endregion
}
