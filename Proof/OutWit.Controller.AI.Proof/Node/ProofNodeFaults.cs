using Microsoft.Extensions.Logging;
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

    /// <summary>The sentence of a machine whose store is too deep for the toolchain's programs (Windows).</summary>
    public const string DEEP = "the store's folder is too deep on this machine: Lean's programs on Windows do not open the longest path in it";

    /// <summary>The sentence of a machine whose folder for a job is too deep for the programs that work in it (Windows).</summary>
    public const string DEEP_JOB = "the job's folder is too deep on this machine: Lean's programs on Windows do not open the longest path in it";

    /// <summary>The sentence of a machine without a git, for whose platform no portable one is pinned.</summary>
    public const string NO_GIT = "git is not on this machine: a replay profile is made with Mathlib's own tool, which needs it";

    /// <summary>The sentence of a machine without a git that could not have the pinned portable one.</summary>
    public const string GIT = "this machine has no git, and could not get the pinned portable one ready";

    /// <summary>The sentence of a machine without a curl.</summary>
    public const string NO_CURL = "curl is not on this machine: a replay profile is made with Mathlib's own tool, which needs it";

    /// <summary>The sentences of a machine that can make no replay profile, whatever the revision: what it lacks is its own.</summary>
    public static readonly IReadOnlyList<string> CANNOT_MAKE = [DEEP, DEEP_JOB, NO_GIT, GIT, NO_CURL];

    /// <summary>The sentence of a toolchain whose program did not start for any entry.</summary>
    public const string TOOLCHAIN_NOT_STARTED = "this machine holds the pinned Lean toolchain and could not start it";

    /// <summary>The sentence of a failure nobody foresaw: what happened is in the node's log, since an exception's own text can name a folder of the node.</summary>
    public const string OWN = "this machine could not do the work for a reason of its own (its log says which)";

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

        if (answer.Report.At == ProofProfilePartKind.Git)
            return new ProofPackageException(ProofResultWords.PROFILE_UNAVAILABLE, GIT);

        var deep = answer.Fault == ProofProfileFault.PathTooLong;
        return answer.Fault == ProofProfileFault.Platform || answer.Report.At == ProofProfilePartKind.Toolchain || use == ProofProfileUse.Confirm
            ? new ProofPackageException(ProofResultWords.TOOLCHAIN_UNAVAILABLE, deep ? DEEP : TOOLCHAIN)
            : new ProofPackageException(ProofResultWords.PROFILE_UNAVAILABLE, deep ? DEEP : PROFILE);
    }

    /// <summary>
    /// Holds a job's folder to what the programs that work in it open on Windows. A path too long for them is this
    /// machine's, and says nothing of what the package asks.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <param name="below">The length of the longest path below it.</param>
    /// <param name="code">The fault's code.</param>
    /// <param name="logger">The node's log, which is told the figures.</param>
    /// <exception cref="ProofPackageException">The folder is too deep.</exception>
    public static void EnsureDepth(string folder, int below, string code, ILogger logger)
    {
        var longest = folder.Length + 1 + below;
        if (ProofProfileDepth.Fits(longest))
            return;

        logger.LogWarning("Proof: {Reason}", ProofProfileDepth.TooDeep("the job's folder", folder, longest));
        throw new ProofPackageException(code, DEEP_JOB);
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
    /// A failure of the node's own that nobody foresaw. It is given back as an answer without rows and is never thrown out
    /// of an activity: the server takes one failed task for the whole share of the node as failed, and Grid sends all of it
    /// elsewhere, the packages that were done with the one that was not.
    /// </summary>
    /// <returns>The fault.</returns>
    public static ProofPackageException Own()
    {
        return new ProofPackageException(ProofResultWords.TOOLCHAIN_UNAVAILABLE, OWN);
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
