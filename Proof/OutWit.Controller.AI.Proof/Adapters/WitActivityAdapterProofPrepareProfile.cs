using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// <c>Proof.PrepareProfile</c>: the profile made ready on this node (<see cref="ProofNodePreparation"/>): the <c>check</c> profile by its
/// id, or a replay profile by its document.
/// </summary>
internal sealed class WitActivityAdapterProofPrepareProfile : WitActivityAdapterFunction<WitActivityProofPrepareProfile>
{
    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofPrepareProfile(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
        BlobService = blobService;
        Services = services;
    }

    #endregion

    #region Processing

    /// <summary>Makes the profile ready and returns what it took.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A task that ends when the profile is held, or cannot be.</returns>
    protected override async Task Process(WitActivityProofPrepareProfile activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        // The check profile by its id (a String), or a replay profile by its document (a ProofProfileRef).
        string? profile = null;
        var replay = pool.TryGetValue(activity.Profile, out ProofProfileRefData? reference) && reference != null;
        if (!replay && !pool.TryGetValue(activity.Profile, out profile))
            throw new InvalidOperationException("Failed to get parameter 'Profile'.");

        var progress = ProofNodeProgress.Enter(status.JobId, ProofNodeWork.Prepare, 1, ProofActivityProgressReporter.Create(ProcessingManager, status.JobId), Logger);
        ProofPreparationData prepared;
        try
        {
            var node = ProofNode.Of(Services, Logger);
            var token = ProcessingManager.CancellationToken(status.JobId);
            prepared = replay
                ? await ProofNodePreparation.RunAsync(node, reference!, BlobService, progress, Logger, token).ConfigureAwait(false)
                : await ProofNodePreparation.RunAsync(node, profile ?? "", progress, Logger, token).ConfigureAwait(false);
        }
        catch (Exception exception) when (ProofAdapterTools.IsOwn(exception, ProcessingManager.CancellationToken(status.JobId)))
        {
            Logger.LogError(exception, "Proof: the preparation failed on this node");
            var own = ProofNodeFaults.Own();
            prepared = new ProofPreparationData { ProfileId = reference?.Id ?? ProofProfilePins.ID, Prepared = ProofResultWords.NONE, FaultCode = own.Code, FaultMessage = own.Message };
        }
        finally
        {
            progress.Leave(1);
        }

        if (!pool.TrySetValue(activity.ReturnReference, prepared))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: one parameter, the variable that holds the profile's id.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofPrepareProfile CreateActivity(IWitParameter[] parameters)
    {
        return new WitActivityProofPrepareProfile { Profile = ProofAdapterTools.References(parameters, Logger, "Profile")[0] };
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    private IServiceProvider Services { get; }

    #endregion
}
