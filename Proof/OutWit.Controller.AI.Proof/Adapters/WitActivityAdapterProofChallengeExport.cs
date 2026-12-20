using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.ChallengeExport</c> on a node: the challenges of a package exported (<see cref="ProofPackageTaskChallenge"/>). It runs the same programs on the same profile as a check, so the check's rate is its rate.</summary>
internal sealed class WitActivityAdapterProofChallengeExport : WitActivityAdapterProofPackage<WitActivityProofChallengeExport>
{
    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofChallengeExport(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Processing

    /// <summary>
    /// Works on the package the activity names: a <c>check</c> package of challenges, or the challenge of a <c>replay</c>,
    /// which is elaborated on the revision's profile (<see cref="ProofChallengeTaskReplay"/>).
    /// </summary>
    /// <param name="activity">The activity.</param>
    /// <param name="pool">The job's variables.</param>
    /// <param name="activityStatus">The activity's status, or null.</param>
    /// <param name="status">The processing status.</param>
    /// <returns>A task that ends when the answer is set.</returns>
    protected override async Task Process(WitActivityProofChallengeExport activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        if (!pool.TryGetValue(PackageOf(activity), out ProofChallengePackageData? replay) || replay == null)
        {
            await base.Process(activity, pool, activityStatus, status).ConfigureAwait(false);
            return;
        }

        ProofChallengeExportData result;
        var token = ProcessingManager.CancellationToken(status.JobId);
        try
        {
            using var folder = new ProofWorkFolder(Services, ProofAdapterTools.WORK_LABEL);
            var progress = ProofNodeProgress.Enter(status.JobId, Work, 1, ProofActivityProgressReporter.Create(ProcessingManager, status.JobId), Logger);
            var worked = false;
            try
            {
                result = await new ProofChallengeTaskReplay(ProofNode.Of(Services, Logger), BlobService, Logger).RunAsync(replay, folder.Path, progress, token).ConfigureAwait(false);
                worked = true;
            }
            finally
            {
                progress.Leave(worked ? 0 : 1);
            }
        }
        catch (Exception exception) when (ProofAdapterTools.IsOwn(exception, ProcessingManager.CancellationToken(status.JobId)))
        {
            Logger.LogError(exception, "Proof: a challenge's package failed on this node");
            var own = ProofNodeFaults.Own();
            result = new ProofChallengeExportData { Ticket = ProofTickets.IsWellFormed(replay.Ticket) ? replay.Ticket : "", FaultCode = own.Code, FaultMessage = own.Message };
        }

        if (!pool.TrySetValue(activity.ReturnReference, result))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override IWitReference? PackageOf(WitActivityProofChallengeExport activity)
    {
        return activity.Package;
    }

    /// <inheritdoc />
    protected override Task<ProofResultBatchData> RunAsync(ProofNode node, ProofBatchData package, string folder, ProofNodeProgress progress, CancellationToken token)
    {
        return new ProofPackageTaskChallenge(node, BlobService, Logger).RunAsync(package, folder, progress, token);
    }

    /// <inheritdoc />
    protected override Task<WitBenchmarkResult> MeasureAsync(ProofNode node, string folder, CancellationToken token)
    {
        return new ProofBenchmarkChallenge(node, Logger).MeasureAsync(folder, token);
    }

    /// <inheritdoc />
    protected override WitActivityProofChallengeExport CreateActivity(IWitReference package)
    {
        return new WitActivityProofChallengeExport { Package = package };
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override ProofNodeWork Work => ProofNodeWork.Challenges;

    #endregion
}
