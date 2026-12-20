using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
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
/// What the two activities of the full stage share (<c>Proof.Compare</c>, <c>Proof.Kernel</c>): one
/// parameter, the package (small and inline: the exports are named by their blobs); the job's token and
/// progress; a working folder removed at the end, which holds the exports as the programs read them; the
/// copy's result as the return value (<see cref="ProofVerificationTask"/>). A package the node cannot work
/// on comes back with the code of why (<see cref="ProofVerificationResultData.FaultCode"/>); a cancelled
/// package returns nothing; a failure of the node's own that nobody foresaw comes back as a fault too, in
/// fixed words, and what happened is in the node's log. The machine is measured as for a confirmation: the
/// comparator on a small pair of exports, which needs the toolchain alone.
/// </summary>
/// <typeparam name="TActivity">The activity.</typeparam>
internal abstract class WitActivityAdapterProofVerification<TActivity> : WitActivityAdapterFunction<TActivity>
    where TActivity : WitActivityFunction
{
    #region Constants

    /// <summary>The label of a verification's folder.</summary>
    public const string WORK_LABEL = "proof-verification";

    #endregion

    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    protected WitActivityAdapterProofVerification(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, ProofLoggerGuarded.Wrap(logger))
    {
        BlobService = blobService;
        Services = services;
    }

    #endregion

    #region Processing

    /// <summary>Works on the package the activity names and returns the copy's result.</summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A task that ends when the result is set or the package is refused.</returns>
    protected sealed override async Task Process(TActivity activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        if (!pool.TryGetValue(PackageOf(activity), out ProofVerificationPackageData? package) || package == null)
            throw new InvalidOperationException("Failed to get parameter 'Package'.");

        ProofVerificationResultData result;
        try
        {
            result = await WorkAsync(package, status.JobId, ProcessingManager.CancellationToken(status.JobId)).ConfigureAwait(false);
        }
        catch (Exception exception) when (ProofAdapterTools.IsOwn(exception, ProcessingManager.CancellationToken(status.JobId)))
        {
            Logger.LogError(exception, "Proof: a verification failed on this node");
            var own = ProofNodeFaults.Own();
            result = new ProofVerificationResultData { Verification = package.Verification ?? "", Ticket = ProofTickets.IsWellFormed(package.Ticket) ? package.Ticket : "", FaultCode = own.Code, FaultMessage = own.Message };
        }

        if (!pool.TrySetValue(activity.ReturnReference, result))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    /// <summary>
    /// Works on one package.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="jobId">The job, for the progress.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The copy's result, or a result with a fault code.</returns>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    internal async Task<ProofVerificationResultData> WorkAsync(ProofVerificationPackageData package, Guid jobId, CancellationToken token)
    {
        using var folder = new ProofWorkFolder(Services, WORK_LABEL);
        var progress = new ProofReplayProgress(ProofActivityProgressReporter.Create(ProcessingManager, jobId));
        return await new ProofVerificationTask(ProofNode.Of(Services, Logger), BlobService, Logger).RunAsync(VerificationOf(package), package, folder.Path, progress, token).ConfigureAwait(false);
    }

    /// <summary>
    /// The work of a package in the benchmark's unit, a small confirmation: by the bytes the program
    /// reads, at the rate the kits were measured at against the benchmark's pair.
    /// </summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <returns>The estimate.</returns>
    protected sealed override double EstimateWork(TActivity activity, IWitVariablesCollection pool)
    {
        return pool.TryGetValue(PackageOf(activity), out ProofVerificationPackageData? package) && package != null
            ? Math.Max(1, (package.ExportBytes + (VerificationOf(package) == ProofResultWords.COMPARE ? package.ChallengeExportBytes : 0)) / BytesPerUnit)
            : 1.0;
    }

    /// <summary>
    /// Measures this node as for a confirmation. It never throws but for a cancel: a controller one of whose
    /// benchmarks gives no result is offered no work at all, so a machine that cannot do this work reports the
    /// unmeasured result and stays what it is for the others.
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
            result = await new ProofBenchmarkConfirm(ProofNode.Of(Services, Logger), Logger).MeasureAsync(folder.Path, cancellationToken).ConfigureAwait(false);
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

    #region Functions

    /// <summary>The verification a package is worked on as: the activity's own, which the package must ask for.</summary>
    /// <param name="package">The package.</param>
    /// <returns>The verification.</returns>
    protected virtual string VerificationOf(ProofVerificationPackageData package)
    {
        return Verification;
    }

    #endregion

    #region Properties

    /// <summary>What the activity makes: <c>compare</c> or <c>kernel</c>.</summary>
    protected abstract string Verification { get; }

    /// <summary>The bytes the program reads for one unit of the benchmark's work.</summary>
    protected abstract double BytesPerUnit { get; }

    /// <summary>The host's blobs.</summary>
    protected IWitBlobService BlobService { get; }

    private IServiceProvider Services { get; }

    #endregion
}
