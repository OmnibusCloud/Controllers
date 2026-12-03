using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// The node faults of what can fail on a node before an entry is worked on, each with a sentence in
/// fixed words: what happened in detail (sizes, an error's number) is in the node's own log, since a
/// fault's sentence leaves the machine.
/// </summary>
internal static class ProofNodeFaults
{
    #region Constants

    /// <summary>The sentence of a machine that cannot hold what a package needs.</summary>
    public const string MEMORY = "this machine has not the memory the package needs, or has not had it for long";

    /// <summary>The sentence of a machine without the disk.</summary>
    public const string DISK = "this machine has not the free disk the package needs";

    /// <summary>The sentence of a toolchain that could not be had.</summary>
    public const string TOOLCHAIN = "this machine could not get the pinned Lean toolchain ready";

    /// <summary>The sentence of a profile that could not be had.</summary>
    public const string PROFILE = "this machine could not get the pinned profile ready";

    /// <summary>The sentence of a toolchain whose program did not start for any entry.</summary>
    public const string TOOLCHAIN_NOT_STARTED = "this machine holds the pinned Lean toolchain and could not start it";

    /// <summary>The sentence of a profile that did not load for any entry.</summary>
    public const string PROFILE_NOT_LOADED = "this machine holds the pinned profile and Lean did not load it";

    #endregion

    #region Functions

    /// <summary>
    /// The fault of a preparation that gave no profile.
    /// </summary>
    /// <param name="answer">What the preparation came to.</param>
    /// <param name="use">What the profile was wanted for.</param>
    /// <returns>The fault, to be thrown.</returns>
    public static ProofPackageException Of(ProofProfileAnswer answer, ProofProfileUse use)
    {
        if (answer.Fault == ProofProfileFault.Disk)
            return Disk();

        return answer.Fault == ProofProfileFault.Platform || answer.Report.At == ProofProfilePartKind.Toolchain || use == ProofProfileUse.Confirm
            ? new ProofPackageException(ProofResultWords.TOOLCHAIN_UNAVAILABLE, TOOLCHAIN)
            : new ProofPackageException(ProofResultWords.PROFILE_UNAVAILABLE, PROFILE);
    }

    /// <summary>A machine that cannot hold what a package needs.</summary>
    /// <returns>The fault, to be thrown.</returns>
    public static ProofPackageException Memory()
    {
        return new ProofPackageException(ProofResultWords.MEMORY_INSUFFICIENT, MEMORY);
    }

    /// <summary>A machine without the disk a package's work needs.</summary>
    /// <returns>The fault, to be thrown.</returns>
    public static ProofPackageException Disk()
    {
        return new ProofPackageException(ProofResultWords.DISK_INSUFFICIENT, DISK);
    }

    /// <summary>
    /// When no entry could be run for want of Lean itself, the package has no answer from this machine, and
    /// says which want it was.
    /// </summary>
    /// <param name="causes">Why each entry that was to run has no verdict.</param>
    /// <exception cref="ProofPackageException">None could be run.</exception>
    public static void EnsureWorked(IReadOnlyCollection<ProofCheckCause> causes)
    {
        if (causes.Count == 0 || !causes.All(ProofCheckRows.IsUnavailable))
            return;

        if (causes.Contains(ProofCheckCause.NotAdmitted))
            throw Memory();

        throw causes.Contains(ProofCheckCause.NotStarted)
            ? new ProofPackageException(ProofResultWords.TOOLCHAIN_UNAVAILABLE, TOOLCHAIN_NOT_STARTED)
            : new ProofPackageException(ProofResultWords.PROFILE_UNAVAILABLE, PROFILE_NOT_LOADED);
    }

    #endregion
}
