using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.Certify</c> on the host: a replay's four documents written from its settled state, held to each other and stored (<see cref="ProofReplayCertify"/>).</summary>
internal sealed class WitActivityAdapterProofCertify : WitActivityAdapterProofHost<WitActivityProofCertify>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofCertify(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Processing

    /// <inheritdoc />
    protected override async Task RunAsync(WitActivityProofCertify activity, IWitVariablesCollection pool, ProofHostCall call)
    {
        var (blobId, alarms) = await ProofReplayCertify.RunAsync(ProofAdapterTools.Blob(pool, activity.Run, "Run"), call);
        Logger.LogInformation("Proof.Certify: the documents are written; alarms: {Alarms}", alarms.Count == 0 ? "none" : string.Join(", ", alarms));
        Return(activity, pool, blobId);
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the ledger.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofCertify CreateActivity(IWitParameter[] parameters)
    {
        return new WitActivityProofCertify { Run = ProofAdapterTools.References(parameters, Logger, "Run")[0] };
    }

    #endregion
}
