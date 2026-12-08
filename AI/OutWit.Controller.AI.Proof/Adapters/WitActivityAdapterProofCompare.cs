using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.Compare</c> on a node: the comparator on two exports under the caps (<see cref="Node.ProofVerificationTask"/>).</summary>
internal sealed class WitActivityAdapterProofCompare : WitActivityAdapterProofVerification<WitActivityProofCompare>
{
    #region Constants

    /// <summary>The bytes of the two exports the comparator reads in the time of one confirmation of the benchmark: the kits' 0.55 GB took about 20 of them.</summary>
    private const double BYTES_PER_UNIT = 25e6;

    #endregion

    #region Constructors

    /// <summary>Makes the adapter of a host or a node.</summary>
    /// <param name="processingManager">The host's processing manager.</param>
    /// <param name="blobService">The host's blob service.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="logger">The host's logger.</param>
    public WitActivityAdapterProofCompare(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override IWitReference? PackageOf(WitActivityProofCompare activity)
    {
        return activity.Package;
    }

    /// <inheritdoc />
    protected override WitActivityProofCompare CreateActivity(IWitReference package)
    {
        return new WitActivityProofCompare { Package = package };
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    protected override string Verification => ProofResultWords.COMPARE;

    /// <inheritdoc />
    protected override double BytesPerUnit => BYTES_PER_UNIT;

    #endregion
}
