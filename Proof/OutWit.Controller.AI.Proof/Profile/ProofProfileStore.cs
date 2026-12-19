using System.Globalization;
using System.Security.Cryptography;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The folder a node keeps toolchains and profiles in:
/// <code>
/// lock               held by the one preparation that works in the store
/// parts/NAME/        a part that is whole: record.json, files.tsv (the list of its files), files/
/// use/NAME           held by everyone who uses the part of that name
/// fetch/DIGEST       an archive on its way, or whole, until what it unpacks to is held
/// staging/NAME/      a part on its way: what a preparation left when it was ended is removed by the next
/// </code>
/// A part is made in <c>staging</c> and moved into <c>parts</c> in one step, its record the last
/// thing written before, so a folder in <c>parts</c> is whole or has no record. Nothing in
/// <c>parts</c> is changed after. What is no longer needed is removed only when nobody uses it.
/// <para>
/// Everything is done under the store's lock but using a part and looking what is held. The folder
/// is the store's alone, and it touches nothing outside it
/// (<see cref="ProofProfileRemoval"/>).
/// </para>
/// </summary>
internal sealed class ProofProfileStore
{
    #region Constants

    private const string LOCK = "lock";
    private const string PARTS = "parts";
    private const string USE = "use";
    private const string FETCH = "fetch";
    private const string STAGING = "staging";
    private const int KEY_SHOWN = 8;
    private const int STAGED = 8;
    private const int MOVES = 60;

    private static readonly TimeSpan MOVE_AGAIN = TimeSpan.FromMilliseconds(500);

    #endregion

    #region Constructors

    /// <summary>
    /// Opens a store; nothing is made or read yet.
    /// </summary>
    /// <param name="root">Gives the store's folder.</param>
    /// <exception cref="ArgumentNullException">The root is null.</exception>
    public ProofProfileStore(IProofProfileRoot root)
    {
        ArgumentNullException.ThrowIfNull(root);

        Folder = Path.GetFullPath(root.Folder);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Takes the store for one preparation, or waits for the one that has it; its folders are made.
    /// </summary>
    /// <param name="waiting">Told once when another preparation has the store.</param>
    /// <param name="token">Cancels the wait.</param>
    /// <returns>The store's lock, to be disposed when the preparation has ended.</returns>
    /// <exception cref="ProofProfileException">The store's folder could not be made.</exception>
    /// <exception cref="OperationCanceledException">The wait was cancelled.</exception>
    public async Task<IDisposable> EnterAsync(Action? waiting, CancellationToken token)
    {
        try
        {
            foreach (var folder in new[] { PARTS, USE, FETCH, STAGING })
                Directory.CreateDirectory(Path.Combine(Folder, folder));

            return await ProofProfileLock.AloneAsync(Path.Combine(Folder, LOCK), waiting, token).ConfigureAwait(false);
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            throw ProofProfileException.Files("the store's folder could not be opened", exception);
        }
    }

    /// <summary>
    /// Every part the store holds that is whole, as far as its record, its list and the sizes of its
    /// files say. May be asked without the store's lock.
    /// </summary>
    /// <returns>The parts.</returns>
    public IReadOnlyList<ProofProfileHeld> Held()
    {
        return Names().Select(name => Open(name, out _)).OfType<ProofProfileHeld>().ToList();
    }

    /// <summary>
    /// Looks for a part, by what it is.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="problem">When it is not held whole and something of it is there: what is wrong with that, in words; otherwise null.</param>
    /// <returns>The part, whole; null when the store does not hold it so.</returns>
    public ProofProfileHeld? Find(ProofProfilePart part, out string? problem)
    {
        problem = null;
        foreach (var name in Names().Where(name => name.StartsWith(NameOf(part), StringComparison.Ordinal)))
        {
            var held = Open(name, out var wrong);
            if (held != null && (held.Record.Kind != part.Kind || held.Record.Key != part.Key))
                continue;

            wrong ??= Judge(part, held!);
            if (wrong == null)
            {
                problem = null;
                return held;
            }

            problem ??= wrong;
        }

        return null;
    }

    /// <summary>Removes what ended preparations left: every folder a part was made in, and every archive, whole or in part, that is not needed any more.</summary>
    /// <param name="archives">The archives that are: those of the parts still to be made.</param>
    public void Tidy(IEnumerable<ProofProfileArchive> archives)
    {
        foreach (var left in Entries(STAGING))
            ProofProfileRemoval.Remove(Folder, left);

        var kept = archives.Select(FileOf).ToHashSet(StringComparer.Ordinal);
        foreach (var left in Entries(FETCH).Where(left => !kept.Contains(left)))
            ProofProfileRemoval.Remove(Folder, left);
    }

    /// <summary>Makes a folder a part is made in: empty, and the preparation's alone.</summary>
    /// <returns>The folder.</returns>
    /// <exception cref="IOException">The folder could not be made.</exception>
    public string Stage()
    {
        var folder = Path.Combine(Folder, STAGING, RandomNumberGenerator.GetHexString(STAGED, lowercase: true));
        Directory.CreateDirectory(Path.Combine(folder, ProofProfileHeld.FILES));
        return folder;
    }

    /// <summary>
    /// Puts a part that is whole into its place: the list and the record are written beside its files,
    /// and the folder is moved in one step.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="staged">The folder it was made in; its files are in the folder <see cref="ProofProfileHeld.FILES"/>.</param>
    /// <param name="list">The list of its files, as they were read from the disk.</param>
    /// <param name="token">Cancels the move before it is done.</param>
    /// <returns>The part as it is held.</returns>
    /// <exception cref="ProofProfileException">A file of the part has too long a path in its place for the toolchain's programs.</exception>
    /// <exception cref="IOException">The part could not be put into its place.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder may not be moved.</exception>
    /// <exception cref="OperationCanceledException">The move was cancelled.</exception>
    public async Task<ProofProfileHeld> InstallAsync(ProofProfilePart part, string staged, ProofProfileList list, CancellationToken token)
    {
        var record = new ProofProfileRecord { Kind = part.Kind, Id = part.Id, Key = part.Key, ListSha256 = list.Sha256 };
        File.WriteAllBytes(Path.Combine(staged, ProofProfileHeld.LIST), list.Encode());
        record.Write(staged);

        // A name of its own beside one that is still there (broken, and perhaps still in use).
        var place = Path.Combine(Folder, PARTS, NameOf(part));
        for (var count = 2; Path.Exists(place); count++)
            place = Path.Combine(Folder, PARTS, string.Create(CultureInfo.InvariantCulture, $"{NameOf(part)}-{count}"));

        EnsureDepth(Path.Combine(place, ProofProfileHeld.FILES).Length + 1 + list.Longest);

        // Right after many files were written a scanner of the machine may hold one of them open, and
        // Windows then refuses to move their folder: it is asked again for a while.
        for (var attempt = 1; ; attempt++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                Directory.Move(staged, place);
                break;
            }
            catch (Exception exception) when (ProofProfileException.IsOfFiles(exception) && attempt < MOVES)
            {
                await Task.Delay(MOVE_AGAIN, token).ConfigureAwait(false);
            }
        }

        return new ProofProfileHeld { Folder = place, Record = record, List = list };
    }

    /// <summary>
    /// Holds a part for a user: it is not removed until the hold is disposed. Asked for under the
    /// store's lock.
    /// </summary>
    /// <param name="held">The part.</param>
    /// <returns>The hold.</returns>
    /// <exception cref="IOException">The hold's file could not be opened.</exception>
    /// <exception cref="UnauthorizedAccessException">The hold's file may not be opened.</exception>
    public IDisposable Use(ProofProfileHeld held)
    {
        var use = UseOf(Path.GetFileName(held.Folder));
        var hold = ProofProfileLock.Shared(use);
        try
        {
            // When it was used last: the replay profiles nobody used the longest go first.
            File.SetLastWriteTimeUtc(use, DateTime.UtcNow);
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            // The hold stands; the part only looks older than it is.
        }

        return hold;
    }

    /// <summary>
    /// Removes every part but those named, as far as nobody uses them: what is in use stays for the
    /// next sweep.
    /// </summary>
    /// <param name="keep">The parts to keep.</param>
    /// <param name="spare">More parts to keep when they are there, whole or not: those a preparation did not look at.</param>
    /// <returns>The names of the parts removed.</returns>
    public IReadOnlyList<string> Sweep(IReadOnlyCollection<ProofProfileHeld> keep, IEnumerable<ProofProfilePart>? spare = null)
    {
        var kept = keep.Select(held => held.Folder).ToHashSet(StringComparer.Ordinal);
        kept.UnionWith(ProofProfileKeeping.Replays(this, keep));
        var spared = (spare ?? []).Select(NameOf).ToList();
        return RemoveUnused(Entries(PARTS).Where(folder => !kept.Contains(folder) && !spared.Any(name => Path.GetFileName(folder).StartsWith(name, StringComparison.Ordinal))));
    }

    /// <summary>The folders of the parts the store holds, whole or not.</summary>
    /// <returns>Their full paths.</returns>
    public IReadOnlyList<string> Parts()
    {
        return Entries(PARTS);
    }

    /// <summary>When a part was used last: when it was last held, or else when it was put into its place.</summary>
    /// <param name="folder">The part's folder.</param>
    /// <returns>The time, in UTC.</returns>
    public DateTime LastUsed(string folder)
    {
        var use = new FileInfo(UseOf(Path.GetFileName(folder)));
        return use.Exists ? use.LastWriteTimeUtc : Directory.GetLastWriteTimeUtc(folder);
    }

    /// <summary>Removes parts by their folders, as far as nobody uses them.</summary>
    /// <param name="folders">The parts' folders.</param>
    /// <returns>The names of the parts removed.</returns>
    public IReadOnlyList<string> Remove(IEnumerable<string> folders)
    {
        return RemoveUnused(folders);
    }

    /// <summary>
    /// Removes what is there of a part the store does not hold whole (<see cref="Find"/> found none), as
    /// far as nobody uses it: it is of no use, and its disk is needed for the part made again.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <returns>The names of what was removed.</returns>
    public IReadOnlyList<string> Drop(ProofProfilePart part)
    {
        return RemoveUnused(Entries(PARTS).Where(folder => Path.GetFileName(folder).StartsWith(NameOf(part), StringComparison.Ordinal)));
    }

    /// <summary>The file an archive is fetched into.</summary>
    /// <param name="archive">The archive.</param>
    /// <returns>The file's path.</returns>
    public string FileOf(ProofProfileArchive archive)
    {
        return Path.Combine(Folder, FETCH, archive.Sha256[..(3 * KEY_SHOWN)]);
    }

    /// <summary>How long the longest path of a part is in this store, where it is made or where it is held.</summary>
    /// <param name="part">The part.</param>
    /// <returns>The length, in characters.</returns>
    public int LongestPath(ProofProfilePart part)
    {
        ArgumentNullException.ThrowIfNull(part);

        return LongestPath(part.Kind, part.Longest, part.LongestMade);
    }

    /// <summary>The same of a part whose longest names are given.</summary>
    /// <param name="kind">The part's kind.</param>
    /// <param name="held">The length of the longest path below its files as it is held.</param>
    /// <param name="made">The length of the longest one the toolchain's programs write there while it is made.</param>
    /// <returns>The length, in characters.</returns>
    public int LongestPath(ProofProfilePartKind kind, int held, int made)
    {
        // The folders' names by their lengths: a part made again stands beside a broken one with a number after its name.
        var place = Path.Combine(Folder, PARTS, WordOf(kind) + "-" + new string('0', KEY_SHOWN) + "-2", ProofProfileHeld.FILES);
        var staged = Path.Combine(Folder, STAGING, new string('0', STAGED), ProofProfileHeld.FILES);
        return Math.Max(place.Length + 1 + held, staged.Length + 1 + made);
    }

    /// <summary>Holds the store's folder to what the toolchain's programs open.</summary>
    /// <param name="longest">The length of the longest path in the store, its own folder's included.</param>
    /// <exception cref="ProofProfileException">The folder is too deep.</exception>
    public void EnsureDepth(int longest)
    {
        if (!ProofProfileDepth.Fits(longest))
            throw new ProofProfileException(ProofProfileFault.PathTooLong, ProofProfileDepth.TooDeep("the store's folder", Folder, longest));
    }

    #endregion

    #region Tools

    private List<string> RemoveUnused(IEnumerable<string> folders)
    {
        var removed = new List<string>();
        foreach (var folder in folders)
        {
            var use = UseOf(Path.GetFileName(folder));
            try
            {
                using (var alone = ProofProfileLock.TryAlone(use))
                {
                    if (alone == null)
                        continue;

                    // The record first: what cannot be removed whole is no part any more.
                    ProofProfileRemoval.Remove(Folder, Path.Combine(folder, ProofProfileRecord.FILE));
                    if (!ProofProfileRemoval.Remove(Folder, folder))
                        continue;
                }

                removed.Add(Path.GetFileName(folder));
                ProofProfileRemoval.Remove(Folder, use);
            }
            catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
            {
                // The next sweep meets it again.
            }
        }

        return removed;
    }

    /// <summary>A part of a name, when it is whole; otherwise what is wrong with it.</summary>
    private ProofProfileHeld? Open(string name, out string? problem)
    {
        var folder = Path.Combine(Folder, PARTS, name);
        problem = "it is a link";
        if (new DirectoryInfo(folder).LinkTarget != null)
            return null;

        problem = "it has no whole record";
        if (ProofProfileRecord.Read(folder) is not { } record)
            return null;

        try
        {
            problem = "its list of files is not the one its record names";
            var encoded = File.ReadAllBytes(Path.Combine(folder, ProofProfileHeld.LIST));
            if (Convert.ToHexStringLower(SHA256.HashData(encoded)) != record.ListSha256 || ProofProfileList.Read(encoded) is not { } list)
                return null;

            problem = list.Lacks(Path.Combine(folder, ProofProfileHeld.FILES));
            return problem == null ? new ProofProfileHeld { Folder = folder, Record = record, List = list } : null;
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            problem = "its files could not be read";
            return null;
        }
    }

    private static string? Judge(ProofProfilePart part, ProofProfileHeld held)
    {
        try
        {
            return part.Judge(held);
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            return "its files could not be read";
        }
    }

    private IEnumerable<string> Names()
    {
        return Entries(PARTS).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal);
    }

    private List<string> Entries(string folder)
    {
        try
        {
            var path = Path.Combine(Folder, folder);
            return Directory.Exists(path) ? Directory.EnumerateFileSystemEntries(path).ToList() : [];
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            return [];
        }
    }

    private string UseOf(string name)
    {
        return Path.Combine(Folder, USE, name);
    }

    private static string NameOf(ProofProfilePart part)
    {
        return WordOf(part.Kind) + "-" + part.Key[..KEY_SHOWN];
    }

    private static string WordOf(ProofProfilePartKind kind)
    {
        return kind switch
        {
            ProofProfilePartKind.Toolchain => "lean",
            ProofProfilePartKind.Library => "mathlib",
            ProofProfilePartKind.Module => "witproof",
            ProofProfilePartKind.Which => "which",
            ProofProfilePartKind.StatementCheck => "check",
            ProofProfilePartKind.Release => "rlean",
            ProofProfilePartKind.Cache => "rlib",
            ProofProfilePartKind.Git => "git",
            ProofProfilePartKind.Loop => "repl",
            _ => "part"
        };
    }

    #endregion

    #region Properties

    /// <summary>The store's folder.</summary>
    public string Folder { get; }

    #endregion
}
