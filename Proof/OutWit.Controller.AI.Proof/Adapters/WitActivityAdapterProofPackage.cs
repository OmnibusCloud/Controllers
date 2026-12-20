using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// What the activities that work on a package share: one parameter, the package's reference; the job's
/// token and progress; a working folder removed at the end; the result set as the return value. A package
/// the node cannot work on comes back with the code of why and no blob
/// (<see cref="ProofResultBatchData.FaultCode"/>); a cancelled package returns nothing; a failure of the
/// node's own that nobody foresaw comes back as a fault too, in fixed words, and what happened is in the
/// node's log.
/// </summary>
/// <typeparam name="TActivity">The activity.</typeparam>
internal abstract class WitActivityAdapterProofPackage<TActivity> : WitActivityAdapterFunction<TActivity>
    where TActivity : WitActivityFunction
{
    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    protected WitActivityAdapterProofPackage(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
        BlobService = blobService;
        Services = services;
    }

    #endregion

    #region Processing

    /// <summary>Works on the package the activity names and returns the reference to its rows.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A task that ends when the rows are sent or the package is refused.</returns>
    protected override async Task Process(TActivity activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        if (!pool.TryGetValue(PackageOf(activity), out ProofBatchData? package) || package == null)
            throw new InvalidOperationException("Failed to get parameter 'Package'.");

        ProofResultBatchData result;
        try
        {
            result = await WorkAsync(package, status.JobId, ProcessingManager.CancellationToken(status.JobId)).ConfigureAwait(false);
        }
        catch (Exception exception) when (ProofAdapterTools.IsOwn(exception, ProcessingManager.CancellationToken(status.JobId)))
        {
            Logger.LogError(exception, "Proof: a package failed on this node");
            var own = ProofNodeFaults.Own();
            result = new ProofResultBatchData { Ticket = ProofTickets.IsWellFormed(package.Ticket) ? package.Ticket : "", FaultCode = own.Code, FaultMessage = own.Message };
        }

        if (!pool.TrySetValue(activity.ReturnReference, result))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    /// <summary>
    /// Works on one package.
    /// </summary>
    /// <param name="package">The package's reference.</param>
    /// <param name="jobId">The job, for the share's progress.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The reference to the rows, or a result with a fault code and no blob.</returns>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    internal async Task<ProofResultBatchData> WorkAsync(ProofBatchData package, Guid jobId, CancellationToken token)
    {
        // The folder first: once the package is entered in its job's progress only the finally below takes it out again.
        using var folder = new ProofWorkFolder(Services, ProofAdapterTools.WORK_LABEL);
        var entries = Math.Max(0, package.EntryCount);
        var progress = ProofNodeProgress.Enter(jobId, Work, entries, ProofActivityProgressReporter.Create(ProcessingManager, jobId), Logger);
        var worked = 0;
        try
        {
            var result = await RunAsync(ProofNode.Of(Services, Logger), package, folder.Path, progress, token).ConfigureAwait(false);
            worked = result.ResultCount;
            return result;
        }
        finally
        {
            progress.Leave(entries - worked);
        }
    }

    /// <summary>The work of a package without opening its blob: its entries, the unit the benchmark's rate is in.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <returns>The estimate.</returns>
    protected sealed override double EstimateWork(TActivity activity, IWitVariablesCollection pool)
    {
        return pool.TryGetValue(PackageOf(activity), out ProofBatchData? package) && package != null ? Math.Max(1, package.EntryCount) : 1.0;
    }

    /// <summary>
    /// Measures this node (<see cref="MeasureAsync"/>). It never throws but for a cancel: a controller one of
    /// whose benchmarks gives no result is offered no work at all, so a machine that cannot do this work
    /// reports the unmeasured result and stays what it is for the others.
    /// </summary>
    /// <param name="options">The engine's benchmark options; the measured set is the same whatever they say.</param>
    /// <param name="cancellationToken">Cancels the measurement.</param>
    /// <returns>The rate, or the unmeasured result.</returns>
    public sealed override async Task<IWitBenchmarkResult> RunBenchmark(IWitBenchmarkOptions? options, CancellationToken cancellationToken)
    {
        WitBenchmarkResult result;
        try
        {
            using var folder = new ProofWorkFolder(Services, ProofAdapterTools.BENCHMARK_LABEL);
            result = await MeasureAsync(ProofNode.Of(Services, Logger), folder.Path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Logger.LogWarning(exception, "Proof: the benchmark failed");
            result = ProofBenchmark.Unmeasured(ProofBenchmark.FAILED);
        }

        cancellationToken.ThrowIfCancellationRequested();
        Logger.LogInformation("{Activity}: benchmark: {Result}", typeof(TActivity).Name, ProofBenchmark.Describe(result));
        return result;
    }

    /// <summary>The package a call names.</summary>
    /// <param name="activity">The activity.</param>
    /// <returns>The reference.</returns>
    protected abstract IWitReference? PackageOf(TActivity activity);

    /// <summary>Works on a package.</summary>
    /// <param name="node">The node.</param>
    /// <param name="package">The package's reference.</param>
    /// <param name="folder">Its folder.</param>
    /// <param name="progress">The share's picture.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The reference to the rows, or why the node does not work on it.</returns>
    protected abstract Task<ProofResultBatchData> RunAsync(ProofNode node, ProofBatchData package, string folder, ProofNodeProgress progress, CancellationToken token);

    /// <summary>Measures a node.</summary>
    /// <param name="node">The node.</param>
    /// <param name="folder">A folder for the measurement.</param>
    /// <param name="token">Cancels it.</param>
    /// <returns>The rate, or the unmeasured result.</returns>
    protected abstract Task<WitBenchmarkResult> MeasureAsync(ProofNode node, string folder, CancellationToken token);

    #endregion

    #region Parsing

    /// <summary>Makes the activity of a script's call: one parameter, the package's reference.</summary>
    /// <param name="parameters">The call's parameters.</param>
    /// <returns>The activity.</returns>
    protected sealed override TActivity CreateActivity(IWitParameter[] parameters)
    {
        return CreateActivity(ProofAdapterTools.References(parameters, Logger, "Package")[0]);
    }

    /// <summary>Makes the activity over its package.</summary>
    /// <param name="package">The reference.</param>
    /// <returns>The activity.</returns>
    protected abstract TActivity CreateActivity(IWitReference package);

    #endregion

    #region Properties

    /// <summary>What the activity does with a package's entries.</summary>
    protected abstract ProofNodeWork Work { get; }

    /// <summary>The host's blobs.</summary>
    protected IWitBlobService BlobService { get; }

    /// <summary>The host's services.</summary>
    protected IServiceProvider Services { get; }

    #endregion
}
