using Microsoft.Extensions.Logging;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// What the host's activities of a run share: each works on a thread of its own, in a folder that goes with the
/// call, ends at the job's cancellation, and tells the person who started the run what it does.
/// </summary>
/// <typeparam name="TActivity">The activity.</typeparam>
internal abstract class WitActivityAdapterProofHost<TActivity> : WitActivityAdapterFunction<TActivity> where TActivity : WitActivityFunction
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    protected WitActivityAdapterProofHost(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
        BlobService = blobService;
        Services = services;
    }

    #endregion

    #region Processing

    /// <summary>Runs the activity.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A task that ends when its return value is set.</returns>
    protected sealed override async Task Process(TActivity activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var cancellation = ProcessingManager.CancellationToken(status.JobId);
        using var work = new ProofWorkFolder(Services, ProofAdapterTools.RUN_LABEL);
        var call = new ProofHostCall(BlobService, work.Path, cancellation, ProofActivityProgressReporter.Create(ProcessingManager, status.JobId));

        await Task.Run(() => RunAsync(activity, pool, call), cancellation);
    }

    /// <summary>Does the activity's work and sets its return value.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="call">What it works with.</param>
    /// <returns>A task that ends with the work.</returns>
    protected abstract Task RunAsync(TActivity activity, IWitVariablesCollection pool, ProofHostCall call);

    /// <summary>Sets the activity's return value to a blob.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="blobId">The blob.</param>
    /// <exception cref="InvalidOperationException">The variable did not take it.</exception>
    protected static void Return(TActivity activity, IWitVariablesCollection pool, Guid blobId)
    {
        if (!pool.TrySetValue(activity.ReturnReference, blobId))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    /// <summary>The host's services.</summary>
    protected IServiceProvider Services { get; }

    #endregion
}
