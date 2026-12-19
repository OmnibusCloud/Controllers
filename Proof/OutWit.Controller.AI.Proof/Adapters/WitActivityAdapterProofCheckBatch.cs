using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.CheckBatch</c> on a node: a package of proofs checked (<see cref="ProofPackageTaskCheck"/>).</summary>
internal sealed class WitActivityAdapterProofCheckBatch : WitActivityAdapterProofPackage<WitActivityProofCheckBatch>
{
    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofCheckBatch(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override IWitReference? PackageOf(WitActivityProofCheckBatch activity)
    {
        return activity.Package;
    }

    /// <inheritdoc />
    protected override Task<ProofResultBatchData> RunAsync(ProofNode node, ProofBatchData package, string folder, ProofNodeProgress progress, CancellationToken token)
    {
        return new ProofPackageTaskCheck(node, BlobService, Logger).RunAsync(package, folder, progress, token);
    }

    /// <inheritdoc />
    protected override Task<WitBenchmarkResult> MeasureAsync(ProofNode node, string folder, CancellationToken token)
    {
        return new ProofBenchmarkCheck(node, Logger).MeasureAsync(folder, token);
    }

    /// <inheritdoc />
    protected override WitActivityProofCheckBatch CreateActivity(IWitReference package)
    {
        return new WitActivityProofCheckBatch { Package = package };
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override ProofNodeWork Work => ProofNodeWork.Check;

    #endregion
}
