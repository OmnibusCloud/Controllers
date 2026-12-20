using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.MakeProfile</c>: a revision's replay profile made on this node with Mathlib's own tool (<see cref="ProofProfileMakeTask"/>).</summary>
internal sealed class WitActivityAdapterProofMakeProfile : WitActivityAdapterFunction<WitActivityProofMakeProfile>
{
    #region Constants

    /// <summary>The label of the making's folder.</summary>
    public const string WORK_LABEL = "proof-profile";

    #endregion

    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofMakeProfile(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
        BlobService = blobService;
        Services = services;
    }

    #endregion

    #region Processing

    /// <summary>Makes the profile and returns its document with what it took.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A task that ends when the profile is made, or cannot be.</returns>
    protected override async Task Process(WitActivityProofMakeProfile activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        if (!pool.TryGetValue(activity.Request, out ProofProfileRequestData? request) || request == null)
            throw new InvalidOperationException("Failed to get parameter 'Request'.");

        var progress = ProofNodeProgress.Enter(status.JobId, ProofNodeWork.Profile, 1, ProofActivityProgressReporter.Create(ProcessingManager, status.JobId), Logger);
        ProofProfileMadeData made;
        try
        {
            using var folder = new ProofWorkFolder(Services, WORK_LABEL);
            var node = ProofNode.Of(Services, Logger);
            made = await new ProofProfileMakeTask(node, BlobService, Logger, node.Releases).RunAsync(request, folder.Path, progress, ProcessingManager.CancellationToken(status.JobId))
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (ProofAdapterTools.IsOwn(exception, ProcessingManager.CancellationToken(status.JobId)))
        {
            Logger.LogError(exception, "Proof: the making of a profile failed on this node");
            var own = ProofNodeFaults.Own();
            made = new ProofProfileMadeData { Ticket = ProofTickets.IsWellFormed(request.Ticket) ? request.Ticket : "", FaultCode = own.Code, FaultMessage = own.Message };
        }
        finally
        {
            progress.Leave(0);
        }

        if (!pool.TrySetValue(activity.ReturnReference, made))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    /// <summary>
    /// Says whether this node can make a profile, and how fast it is. One that cannot (no git to be had, too little disk, a
    /// folder too deep) gives the unmeasured result with why, which the planner ranks behind every measured one; one
    /// that can has the rate of the confirmations, which need the toolchain alone as this work does. Nothing is fetched
    /// to find out. It never throws but for a cancel.
    /// </summary>
    /// <param name="options">The engine's benchmark options.</param>
    /// <param name="cancellationToken">Cancels the measurement.</param>
    /// <returns>The rate, or the unmeasured result.</returns>
    public override async Task<IWitBenchmarkResult> RunBenchmark(IWitBenchmarkOptions? options, CancellationToken cancellationToken)
    {
        WitBenchmarkResult result;
        try
        {
            // The job's own label: its folder is as deep as a job's.
            using var folder = new ProofWorkFolder(Services, WORK_LABEL);
            var node = ProofNode.Of(Services, Logger);
            result = ProofProfileMakeMeans.Lack(node, folder.Path, Logger, cancellationToken) is { } lack
                ? ProofBenchmark.Unmeasured(lack)
                : await new ProofBenchmarkConfirm(node, Logger).MeasureAsync(folder.Path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Logger.LogWarning(exception, "Proof: the benchmark failed");
            result = ProofBenchmark.Unmeasured(ProofBenchmark.FAILED);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Logger.LogInformation("{Activity}: benchmark: {Result}", nameof(WitActivityProofMakeProfile), ProofBenchmark.Describe(result));
        return result;
    }

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: one parameter, the revision's request.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected override WitActivityProofMakeProfile CreateActivity(IWitParameter[] parameters)
    {
        return new WitActivityProofMakeProfile { Request = ProofAdapterTools.References(parameters, Logger, "Request")[0] };
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    private IServiceProvider Services { get; }

    #endregion
}
