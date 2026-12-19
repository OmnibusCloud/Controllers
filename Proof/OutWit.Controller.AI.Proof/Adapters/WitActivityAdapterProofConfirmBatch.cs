using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.ConfirmBatch</c> on a node: a package of confirmations (<see cref="ProofPackageTaskConfirm"/>).</summary>
internal sealed class WitActivityAdapterProofConfirmBatch : WitActivityAdapterProofPackage<WitActivityProofConfirmBatch>
{
    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofConfirmBatch(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override IWitReference? PackageOf(WitActivityProofConfirmBatch activity)
    {
        return activity.Package;
    }

    /// <inheritdoc />
    protected override Task<ProofResultBatchData> RunAsync(ProofNode node, ProofBatchData package, string folder, ProofNodeProgress progress, CancellationToken token)
    {
        return new ProofPackageTaskConfirm(node, BlobService, Logger).RunAsync(package, folder, progress, token);
    }

    /// <inheritdoc />
    protected override Task<WitBenchmarkResult> MeasureAsync(ProofNode node, string folder, CancellationToken token)
    {
        return new ProofBenchmarkConfirm(node, Logger).MeasureAsync(folder, token);
    }

    /// <inheritdoc />
    protected override WitActivityProofConfirmBatch CreateActivity(IWitReference package)
    {
        return new WitActivityProofConfirmBatch { Package = package };
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override ProofNodeWork Work => ProofNodeWork.Confirm;

    #endregion
}
