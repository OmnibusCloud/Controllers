using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.ExportCompiled</c> on a node: the export of a project's compiled files, and its statement check (<see cref="ProofCompiledTaskExport"/>).</summary>
internal sealed class WitActivityAdapterProofExportCompiled : WitActivityAdapterProofCompiled<WitActivityProofExportCompiled, ProofCompiledExportData>
{
    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofExportCompiled(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override IWitReference? PackageOf(WitActivityProofExportCompiled activity)
    {
        return activity.Package;
    }

    /// <inheritdoc />
    protected override Task<ProofCompiledExportData> RunAsync(ProofNode node, ProofCompiledPackageData package, string folder, ProofNodeProgress progress, CancellationToken token)
    {
        return new ProofCompiledTaskExport(node, BlobService, Logger).RunAsync(package, folder, progress, token);
    }

    /// <inheritdoc />
    protected override ProofCompiledExportData Fault(ProofCompiledPackageData package, ProofPackageException own)
    {
        return new ProofCompiledExportData { Ticket = ProofTickets.IsWellFormed(package.Ticket) ? package.Ticket : "", FaultCode = own.Code, FaultMessage = own.Message };
    }

    /// <inheritdoc />
    protected override int EntriesOf(ProofCompiledPackageData package)
    {
        return 1;
    }

    /// <inheritdoc />
    protected override WitActivityProofExportCompiled CreateActivity(IWitReference package)
    {
        return new WitActivityProofExportCompiled { Package = package };
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override ProofNodeWork Work => ProofNodeWork.Export;

    #endregion
}
