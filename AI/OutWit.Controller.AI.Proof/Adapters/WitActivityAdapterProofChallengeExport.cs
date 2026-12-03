using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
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
        return ProofBenchmarkCheck.MeasureAsync(node, folder, Logger, token);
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
