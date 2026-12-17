using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// What a machine must have to make a replay profile, looked at before the work and not met in the middle of it: a
/// pinned toolchain of its platform, folders that are not too deep, a git or a pinned portable one, a curl, and the disk.
/// Each lack has its own word and sentence, whatever the revision asked for.
/// </summary>
internal static class ProofProfileMakeMeans
{
    #region Functions

    /// <summary>
    /// Holds a machine to everything but the disk, which a job asks for once it knows how large its release is
    /// (<see cref="ProofNode.PrepareMakingAsync"/>). Nothing is fetched.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="folder">The job's folder.</param>
    /// <param name="logger">The node's log, which is told the figures of a folder that is too deep.</param>
    /// <param name="token">Cancels the search for the programs.</param>
    /// <returns>The machine's own programs; without a git when the portable one is to be used.</returns>
    /// <exception cref="ProofPackageException">The machine lacks something.</exception>
    /// <exception cref="ProofProfileException">The store is too deep.</exception>
    /// <exception cref="OperationCanceledException">The search was cancelled.</exception>
    public static ProofProfilePrograms Ensure(ProofNode node, string folder, ILogger logger, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(node);

        if (node.Set is not { } set)
            throw new ProofPackageException(ProofResultWords.TOOLCHAIN_UNAVAILABLE, ProofNodeFaults.TOOLCHAIN);

        ProofNodeFaults.EnsureDepth(folder, ProofProfileMathlib.LONGEST, ProofResultWords.PROFILE_UNAVAILABLE, logger);
        node.Store.EnsureDepth(node.Store.LongestPath(ProofProfilePartKind.Cache, ProofProfileReplay.LONGEST, ProofProfileReplay.LONGEST + ProofProfilePacked.HASH.Length));

        var programs = node.Programs(folder, token);
        token.ThrowIfCancellationRequested();
        if (programs.Git == null && set.Git == null)
            throw new ProofPackageException(ProofResultWords.PROFILE_UNAVAILABLE, ProofNodeFaults.NO_GIT);

        if (programs.Curl == null)
            throw new ProofPackageException(ProofResultWords.PROFILE_UNAVAILABLE, ProofNodeFaults.NO_CURL);

        return programs;
    }

    /// <summary>
    /// What a machine lacks to make a profile of a revision like the <c>check</c> profile's, the disk among it. Replay
    /// profiles the store would give up for it count as free. Nothing is fetched, and the figures are in the node's log.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="folder">A folder where a job's would be.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="token">Cancels the search for the programs.</param>
    /// <returns>The sentence; null when it lacks nothing.</returns>
    /// <exception cref="OperationCanceledException">The search was cancelled.</exception>
    public static string? Lack(ProofNode node, string folder, ILogger logger, CancellationToken token)
    {
        try
        {
            var programs = Ensure(node, folder, logger, token);
            var needed = Needed(node.Set!, programs.Git == null);
            var free = node.Free(node.Store.Folder);
            if (free < 0 || free + ProofProfileKeeping.Returnable(node.Store) >= needed)
                return null;

            logger.LogWarning("Proof: the making of a replay profile needs {Needed} bytes of free disk, and the store's volume has {Free}", needed, free);
            return ProofNodeFaults.DISK;
        }
        catch (ProofPackageException refused)
        {
            return refused.Message;
        }
        catch (ProofProfileException deep) when (deep.Fault == ProofProfileFault.PathTooLong)
        {
            logger.LogWarning("Proof: {Reason}", deep.Message);
            return ProofNodeFaults.DEEP;
        }
    }

    /// <summary>The free disk the whole work needs on one volume: a release and a library of the <c>check</c> profile's size, the tool's own folder, and the margin.</summary>
    /// <param name="set">What is pinned.</param>
    /// <param name="needsGit">Whether the portable git is fetched too.</param>
    /// <returns>The bytes.</returns>
    public static long Needed(ProofProfileSet set, bool needsGit)
    {
        ArgumentNullException.ThrowIfNull(set);

        var replay = ProofProfileReplay.Release(set.Toolchain.Version, "", "", set.Toolchain.Archive);
        var needs = new List<ProofProfileNeed>();
        if (needsGit)
            needs.Add(new ProofProfilePartGit(set.Git!).Need(_ => 0));

        needs.Add(ProofProfilePartRelease.NeedOf(set.Toolchain.Archive.Bytes));
        needs.AddRange(set.With(replay).Made(ProofProfileUse.Make).Select(part => part.Need(_ => 0)));
        return ProofProfileNeed.Of(needs) + ProofProfileMathlib.DISK;
    }

    #endregion
}
