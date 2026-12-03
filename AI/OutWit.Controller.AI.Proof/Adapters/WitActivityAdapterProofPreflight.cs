using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// <c>Proof.Preflight</c> on the host: one pass over the item set, a row at a time, and the options checked
/// by name (<see cref="ProofPreflightReport"/>). Options out of range are said, not thrown: the set is
/// still read with each such option at its default. No machine is asked anything.
/// </summary>
internal sealed class WitActivityAdapterProofPreflight : WitActivityAdapterFunction<WitActivityProofPreflight>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofPreflight(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    /// <summary>Makes the preflight of the set and the options the activity names.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A task that ends when the preflight is set.</returns>
    protected override async Task Process(WitActivityProofPreflight activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var path = await BlobService.GetLocalPathAsync(ProofHostTools.Blob(pool, activity.Items, "Items"));
        var options = ProofHostTools.Options(pool, activity.Options);

        // A cancelled job ends the reading at the next row.
        var cancellation = ProcessingManager.CancellationToken(status.JobId);
        var report = await Task.Run(() => ProofPreflightReport.Of(path, options, cancellation), cancellation);

        if (!pool.TrySetValue(activity.ReturnReference, report))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the item set and the options.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofPreflight CreateActivity(IWitParameter[] parameters)
    {
        try
        {
            var references = ProofHostTools.References(parameters, "Items", "Options");
            return new WitActivityProofPreflight { Items = references[0], Options = references[1] };
        }
        catch (Exception e)
        {
            Logger.LogError(e, "Failed to parse activity parameters.");
            throw;
        }
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
