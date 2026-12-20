using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// What a verification of the full stage costs in the unit of the machine's rate, a small confirmation of the benchmark:
/// by the bytes its program reads, at what the kits took against the benchmark's pair. The packages of a fan-out are dealt
/// by these units and the machines' rates, so each verification has its own: the comparator takes about four times as
/// long for a byte as nanoda.
/// </summary>
internal static class ProofVerificationUnits
{
    #region Constants

    /// <summary>The bytes of the two exports the comparator reads in the time of one unit: the kits' 0.55 GB took about 20 of them.</summary>
    public const double COMPARE_BYTES = 25e6;

    /// <summary>The bytes of the export nanoda reads in the time of one unit: the kits' 0.47 GB took about 5 of them.</summary>
    public const double KERNEL_BYTES = 100e6;

    #endregion

    #region Functions

    /// <summary>The units of a package.</summary>
    /// <param name="verification">What it is worked on as: <c>compare</c>, which reads both exports, or <c>kernel</c>, which reads the solution's alone.</param>
    /// <param name="package">The package.</param>
    /// <returns>The units; 1 at the least.</returns>
    public static double Of(string verification, ProofVerificationPackageData package)
    {
        ArgumentNullException.ThrowIfNull(package);

        return Math.Max(1, verification == ProofResultWords.KERNEL ? package.ExportBytes / KERNEL_BYTES : (package.ExportBytes + package.ChallengeExportBytes) / COMPARE_BYTES);
    }

    #endregion
}
