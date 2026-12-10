using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Plan;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// <c>Proof.Split</c> on the host: one pass over the item set, and the packages of its taken items stored as
/// blobs (<see cref="ProofSplit"/>). The working files lie in a folder of the call's own, which goes with it.
/// </summary>
internal sealed class WitActivityAdapterProofSplit : WitActivityAdapterFunction<WitActivityProofSplit>
{
    #region Constructors

    /// <summary>Makes the adapter.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofSplit(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
        BlobService = blobService;
        Services = services;
    }

    #endregion

    #region Processing

    /// <summary>Makes the packages of the set the activity names.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A task that ends when every package is stored.</returns>
    protected override async Task Process(WitActivityProofSplit activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        var path = await BlobService.GetLocalPathAsync(ProofAdapterTools.Blob(pool, activity.Items, "Items"));
        var options = ProofAdapterTools.Options(pool, activity.Options);

        // A cancelled job ends the split at the next row or package.
        var cancellation = ProcessingManager.CancellationToken(status.JobId);
        using var work = new ProofWorkFolder(Services, ProofAdapterTools.SPLIT_LABEL);
        var split = await Task.Run(() => ProofSplit.RunAsync(path, options, BlobService, work.Path, cancellation), cancellation);

        Logger.LogInformation("Proof.Split: {Rows} row(s), {Accepted} taken, {Refused} refused; {Packages} package(s), {Bytes} bytes",
            split.Summary.Rows, split.Summary.Accepted, split.Summary.Refused, split.Packages.Count, split.Packages.Sum(package => package.EntriesBytes));

        if (!ProofAdapterTools.TrySetList(pool, activity.ReturnReference, split.Packages))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: the item set and the options.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofSplit CreateActivity(IWitParameter[] parameters)
    {
        var references = ProofAdapterTools.References(parameters, Logger, "Items", "Options");
        return new WitActivityProofSplit { Items = references[0], Options = references[1] };
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    private IServiceProvider Services { get; }

    #endregion
}
