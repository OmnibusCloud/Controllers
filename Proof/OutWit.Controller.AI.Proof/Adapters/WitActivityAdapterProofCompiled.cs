using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Activities;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary>
/// What the activities of the compiled form on a node share: one parameter, the package (a
/// <c>ProofCompiledPackage</c>); the job's token and progress; a working folder removed at the end; the answer as the
/// return value. A package the node cannot work on comes back with the code of why; a cancelled package returns
/// nothing; a failure of the node's own that nobody foresaw comes back as a fault too, in fixed words, and what happened
/// is in the node's log. The machine's rate is the one a check gives: the same profile's programs, the same memory.
/// </summary>
/// <typeparam name="TActivity">The activity.</typeparam>
/// <typeparam name="TResult">What it returns.</typeparam>
internal abstract class WitActivityAdapterProofCompiled<TActivity, TResult> : WitActivityAdapterFunction<TActivity>
    where TActivity : WitActivityFunction
    where TResult : class
{
    #region Constants

    /// <summary>The label of a package's folder.</summary>
    public const string WORK_LABEL = "proof-compiled";

    #endregion

    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    protected WitActivityAdapterProofCompiled(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
        BlobService = blobService;
        Services = services;
    }

    #endregion

    #region Processing

    /// <summary>Works on the package the activity names and returns its answer.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A task that ends when the answer is set.</returns>
    protected sealed override async Task Process(TActivity activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        if (!pool.TryGetValue(PackageOf(activity), out ProofCompiledPackageData? package) || package == null)
            throw new InvalidOperationException("Failed to get parameter 'Package'.");

        TResult result;
        try
        {
            result = await WorkAsync(package, status.JobId, ProcessingManager.CancellationToken(status.JobId)).ConfigureAwait(false);
        }
        catch (Exception exception) when (ProofAdapterTools.IsOwn(exception, ProcessingManager.CancellationToken(status.JobId)))
        {
            Logger.LogError(exception, "Proof: a package of the compiled form failed on this node");
            var own = ProofNodeFaults.Own();
            result = Fault(package, own);
        }

        if (!pool.TrySetValue(activity.ReturnReference, result))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    /// <summary>
    /// Works on one package.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="jobId">The job, for the share's progress.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The answer, or one with a fault code.</returns>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    internal async Task<TResult> WorkAsync(ProofCompiledPackageData package, Guid jobId, CancellationToken token)
    {
        using var folder = new ProofWorkFolder(Services, WORK_LABEL);
        var entries = EntriesOf(package);
        var progress = ProofNodeProgress.Enter(jobId, Work, entries, ProofActivityProgressReporter.Create(ProcessingManager, jobId), Logger);
        var worked = false;
        try
        {
            var result = await RunAsync(ProofNode.Of(Services, Logger), package, folder.Path, progress, token).ConfigureAwait(false);
            worked = true;
            return result;
        }
        finally
        {
            progress.Leave(worked ? 0 : entries);
        }
    }

    /// <summary>The work of a package: its modules to replay, or one export.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <returns>The estimate.</returns>
    protected sealed override double EstimateWork(TActivity activity, IWitVariablesCollection pool)
    {
        return pool.TryGetValue(PackageOf(activity), out ProofCompiledPackageData? package) && package != null ? Math.Max(1, EntriesOf(package)) : 1.0;
    }

    /// <summary>Measures this node as a check does; it never throws but for a cancel.</summary>
    /// <param name="options">The engine's benchmark options.</param>
    /// <param name="cancellationToken">Cancels the measurement.</param>
    /// <returns>The rate, or the unmeasured result.</returns>
    public sealed override async Task<IWitBenchmarkResult> RunBenchmark(IWitBenchmarkOptions? options, CancellationToken cancellationToken)
    {
        WitBenchmarkResult result;
        try
        {
            using var folder = new ProofWorkFolder(Services, ProofAdapterTools.BENCHMARK_LABEL);
            result = await new ProofBenchmarkCheck(ProofNode.Of(Services, Logger), Logger).MeasureAsync(folder.Path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Logger.LogWarning(exception, "Proof: the benchmark failed");
            result = ProofBenchmark.Unmeasured(ProofBenchmark.FAILED);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>The package a call names.</summary>
    /// <param name="activity">The activity.</param>
    /// <returns>The reference.</returns>
    protected abstract IWitReference? PackageOf(TActivity activity);

    /// <summary>The answer of a package that failed on this node: no work, and why.</summary>
    /// <param name="package">The package.</param>
    /// <param name="own">Why.</param>
    /// <returns>The answer.</returns>
    protected abstract TResult Fault(ProofCompiledPackageData package, ProofPackageException own);

    /// <summary>Works on a package.</summary>
    /// <param name="node">The node.</param>
    /// <param name="package">The package.</param>
    /// <param name="folder">Its folder.</param>
    /// <param name="progress">The share's picture.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The answer, or why the node does not work on it.</returns>
    protected abstract Task<TResult> RunAsync(ProofNode node, ProofCompiledPackageData package, string folder, ProofNodeProgress progress, CancellationToken token);

    /// <summary>How many entries a package's progress counts.</summary>
    /// <param name="package">The package.</param>
    /// <returns>The entries.</returns>
    protected abstract int EntriesOf(ProofCompiledPackageData package);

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

    private IServiceProvider Services { get; }

    #endregion
}
