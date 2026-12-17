using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model.Profile;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// The compiled files a node's own run of Mathlib's tool fetched, put into the store as the revision's library: under
/// the store's lock, in a folder of its own, unpacked by the revision's <c>leantar</c> and pruned to what Lean reads,
/// listed, and moved into its place under the key of that list, as every part is made
/// (<see cref="ProofProfileStore"/>). A store that holds the library whole already keeps it.
/// </summary>
internal static class ProofProfileInstall
{
    #region Functions

    /// <summary>
    /// Installs the library.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="toolchain">The revision's toolchain, held.</param>
    /// <param name="replay">The revision's release.</param>
    /// <param name="packed">The packed files, as the tool left them.</param>
    /// <param name="ltar">Their keys, SHA-256 and sizes, in the same order.</param>
    /// <param name="steps">Where each step's record goes.</param>
    /// <param name="token">The job's token.</param>
    /// <returns>The list of the library's files: its manifest.</returns>
    /// <exception cref="ProofProfileException">The files could not be unpacked or installed, or the volume has not the disk for them.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<ProofProfileList> RunAsync(ProofNode node, ProofLeanSetup toolchain, ProofProfileReplay replay, IReadOnlyList<string> packed,
        IReadOnlyList<ProofProfileLtarData> ltar, List<ProofPreparationStepData> steps, CancellationToken token)
    {
        var store = node.Store;
        using var entered = await store.EnterAsync(null, token).ConfigureAwait(false);
        var unknown = new ProofProfilePartCache(Complete(replay, ltar, "", 0, 0), ProofProfilePartKind.Release, node.Set?.Library);
        EnsureRoom(node, unknown);
        var staged = store.Stage();
        try
        {
            var report = new ProofProfileReport();
            var making = new ProofProfileMaking(null)
            {
                Staged = staged, Store = store, Fetcher = node.Fetcher, Tools = node.Tools, Report = report, Toolchain = new ProofLeanSetup { Root = toolchain.Root }
            };

            var folder = Path.Combine(staged, ProofProfilePartCache.PACKED);
            Directory.CreateDirectory(folder);
            foreach (var file in packed)
                File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));

            var bytes = ltar.Sum(file => file.Bytes);
            ProofProfilePartCache.Unpack(unknown, making, folder, [.. packed.Select(Path.GetFileName).OfType<string>()], bytes, token);
            var list = making.Verify(unknown, bytes, token);

            var part = new ProofProfilePartCache(Complete(replay, ltar, list.Sha256, list.Entries.Count, list.Bytes), ProofProfilePartKind.Release);
            if (store.Find(part, out _) == null)
                await store.InstallAsync(part, staged, list, token).ConfigureAwait(false);
            else
                ProofProfileRemoval.Remove(store.Folder, staged);

            steps.AddRange(report.Steps.Select(ProofProfileMakeTask.Step));
            return list;
        }
        catch
        {
            ProofProfileRemoval.Remove(store.Folder, staged);
            throw;
        }
    }

    #endregion

    #region Tools

    /// <summary>
    /// Holds the store's volume to the files once more, now that their bytes are known: the disk asked for before the
    /// work began was another library's, and others write on the volume as well.
    /// </summary>
    private static void EnsureRoom(ProofNode node, ProofProfilePartCache part)
    {
        var needed = ProofProfileNeed.Of([part.Need(_ => 0)]);
        var free = node.Free(node.Store.Folder);
        if (free >= 0 && free < needed)
        {
            ProofProfileKeeping.MakeRoom(node.Store, [], needed, () => node.Free(node.Store.Folder));
            free = node.Free(node.Store.Folder);
        }

        if (free >= 0 && free < needed)
        {
            throw new ProofProfileException(ProofProfileFault.Disk,
                $"the store's volume has {free} bytes free, and the revision's compiled files need {needed} to be unpacked, with {ProofProfileNeed.MARGIN} left free");
        }
    }

    /// <summary>The replay profile of the release with its compiled files.</summary>
    private static ProofProfileReplay Complete(ProofProfileReplay replay, IReadOnlyList<ProofProfileLtarData> ltar, string manifest, int files, long bytes)
    {
        return new ProofProfileReplay
        {
            Id = replay.Id, Version = replay.Version, Githash = replay.Githash, Mathlib = replay.Mathlib, Archive = replay.Archive, Endpoint = replay.Endpoint,
            Origins = replay.Origins, Packed = [.. ltar.Select(file => new ProofProfileArchive { Url = file.Key, Sha256 = file.Sha256, Bytes = file.Bytes })],
            ManifestSha256 = manifest, Files = files, Bytes = bytes
        };
    }

    #endregion
}
