using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Certify;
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
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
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
        if (activity.Manifest is not null)
        {
            await ReplayAsync(activity, pool, status);
            return;
        }

        var path = await BlobService.GetLocalPathAsync(ProofAdapterTools.Blob(pool, activity.Items, "Items"));
        var options = ProofAdapterTools.Options(pool, activity.Options);

        // A cancelled job ends the reading at the next row.
        var cancellation = ProcessingManager.CancellationToken(status.JobId);
        var report = await Task.Run(() => ProofPreflightReport.Of(path, options, cancellation), cancellation);

        if (!pool.TrySetValue(activity.ReturnReference, report))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    /// <summary>The bounded preflight of a replay (<see cref="ProofReplayPreflight"/>).</summary>
    private async Task ReplayAsync(WitActivityProofPreflight activity, IWitVariablesCollection pool, WitProcessingStatus status)
    {
        var manifest = await BlobService.GetLocalPathAsync(ProofAdapterTools.Blob(pool, activity.Manifest, "Manifest"));
        var challenge = await BlobService.GetLocalPathAsync(ProofAdapterTools.Blob(pool, activity.Challenge, "Challenge"));
        var project = await BlobService.GetLocalPathAsync(ProofAdapterTools.Blob(pool, activity.Project, "Project"));
        var options = ProofAdapterTools.ReplayOptions(pool, activity.Options);

        var cancellation = ProcessingManager.CancellationToken(status.JobId);
        var preflight = await Task.Run(() => ProofReplayPreflight.Of(manifest, challenge, project, options, cancellation), cancellation);
        if (!pool.TrySetValue(activity.ReturnReference, preflight.Data))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the item set and the options.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofPreflight CreateActivity(IWitParameter[] parameters)
    {
        if (parameters.Length == 4)
        {
            var replay = ProofAdapterTools.References(parameters, Logger, "Manifest", "Challenge", "Project", "Options");
            return new WitActivityProofPreflight { Manifest = replay[0], Challenge = replay[1], Project = replay[2], Options = replay[3] };
        }

        var references = ProofAdapterTools.References(parameters, Logger, "Items", "Options");
        return new WitActivityProofPreflight { Items = references[0], Options = references[1] };
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
