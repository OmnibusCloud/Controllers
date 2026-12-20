using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.ReplayModules</c> on a node: a batch of a project's modules replayed, one process a module (<see cref="ProofCompiledTaskReplay"/>).</summary>
internal sealed class WitActivityAdapterProofReplayModules : WitActivityAdapterProofCompiled<WitActivityProofReplayModules, ProofReplayModulesData>
{
    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofReplayModules(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override IWitReference? PackageOf(WitActivityProofReplayModules activity)
    {
        return activity.Package;
    }

    /// <inheritdoc />
    protected override Task<ProofReplayModulesData> RunAsync(ProofNode node, ProofCompiledPackageData package, string folder, ProofNodeProgress progress, CancellationToken token)
    {
        return new ProofCompiledTaskReplay(node, BlobService, Logger).RunAsync(package, folder, progress, token);
    }

    /// <inheritdoc />
    protected override ProofReplayModulesData Fault(ProofCompiledPackageData package, ProofPackageException own)
    {
        return new ProofReplayModulesData { Ticket = ProofTickets.IsWellFormed(package.Ticket) ? package.Ticket : "", FaultCode = own.Code, FaultMessage = own.Message };
    }

    /// <inheritdoc />
    protected override int EntriesOf(ProofCompiledPackageData package)
    {
        return Math.Max(1, package.Batch?.Count ?? 0);
    }

    /// <inheritdoc />
    protected override WitActivityProofReplayModules CreateActivity(IWitReference package)
    {
        return new WitActivityProofReplayModules { Package = package };
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override ProofNodeWork Work => ProofNodeWork.Replay;

    #endregion
}
