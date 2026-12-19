using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Adapters;

/// <summary><c>Proof.Verify</c> on a node: the comparator or nanoda, as the package asks, under the caps (<see cref="Node.ProofVerificationTask"/>).</summary>
internal sealed class WitActivityAdapterProofVerify : WitActivityAdapterProofVerification<WitActivityProofVerify>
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
    public WitActivityAdapterProofVerify(IWitProcessingManager processingManager, IWitBlobService blobService, IServiceProvider services, ILogger logger)
        : base(processingManager, blobService, services, logger)
    {
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    protected override IWitReference? PackageOf(WitActivityProofVerify activity)
    {
        return activity.Package;
    }

    /// <summary>The verification the package asks for: either of the full stage's.</summary>
    /// <param name="package">The package.</param>
    /// <returns>The verification.</returns>
    protected override string VerificationOf(ProofVerificationPackageData package)
    {
        return package.Verification is ProofResultWords.COMPARE or ProofResultWords.KERNEL ? package.Verification : Verification;
    }

    /// <inheritdoc />
    protected override WitActivityProofVerify CreateActivity(IWitReference package)
    {
        return new WitActivityProofVerify { Package = package };
    }

    #endregion

    #region Properties

    /// <summary>The verification a package that asks for neither of the full stage's is held to, and refused by its rules.</summary>
    protected override string Verification => ProofResultWords.COMPARE;

    /// <inheritdoc />
    protected override double BytesPerUnit => BYTES_PER_UNIT;

    #endregion
}
