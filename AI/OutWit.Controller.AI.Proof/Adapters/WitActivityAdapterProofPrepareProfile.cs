using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.PrepareProfile</c>: the profile made ready on this node (<see cref="ProofNodePreparation"/>).</summary>
internal sealed class WitActivityAdapterProofPrepareProfile : WitActivityAdapterFunction<WitActivityProofPrepareProfile>
{
    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofPrepareProfile(IWitProcessingManager processingManager, IServiceProvider services, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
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
        if (!pool.TryGetValue(activity.Profile, out string? profile))
            throw new InvalidOperationException("Failed to get parameter 'Profile'.");

        var progress = ProofNodeProgress.Enter(status.JobId, ProofNodeWork.Prepare, 1, ProofActivityProgressReporter.Create(ProcessingManager, status.JobId), Logger);
        ProofPreparationData prepared;
        try
        {
            prepared = await ProofNodePreparation.RunAsync(ProofNode.Of(Services, Logger), profile ?? "", progress, Logger, ProcessingManager.CancellationToken(status.JobId)).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Logger.LogError(exception, "Proof: the preparation failed on this node");
            throw new InvalidOperationException(ProofAdapterTools.NODE_FAILURE);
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

    private IServiceProvider Services { get; }

    #endregion
}
