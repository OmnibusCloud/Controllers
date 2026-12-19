using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Puts a profile on a machine: the toolchain and the library fetched, unpacked and verified, the
/// controller's module and the pooled program built, each a part of the store
/// (<see cref="ProofProfileStore"/>). What the store holds whole is taken; what it lacks, or holds
/// broken, is made, once; the answer is the Lean the items run with, and a hold on it.
/// <para>
/// One preparation works in a store at a time: a second one, of this process or of another, waits for
/// the first and then finds what it made. Ended at any point, by a cancel or with its whole process,
/// a preparation leaves the archive it was fetching or unpacking and the parts that were whole, and
/// the next goes on from those; what it was making is removed and made again.
/// </para>
/// </summary>
internal sealed class ProofProfilePreparation
{
    #region Fields

    private readonly ProofProfileSet? m_set;
    private readonly ProofProfileStore m_store;
    private readonly ProofProfileFetcher m_fetcher;
    private readonly IProofProfileTools m_tools;
    private readonly Func<string, long> m_free;
    private readonly ProofProfileWork? m_work;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a preparation.
    /// </summary>
    /// <param name="set">What to prepare; null: nothing is pinned for the machine's platform.</param>
    /// <param name="store">Where.</param>
    /// <param name="fetcher">What archives are fetched with.</param>
    /// <param name="tools">The toolchain's programs; null: the toolchain's own.</param>
    /// <param name="free">The free disk of the volume of a folder, in bytes, -1 when unknown; null: the system's word.</param>
    /// <param name="work">What the profile's programs will write outside the store; null: nothing that counts.</param>
    /// <exception cref="ArgumentNullException">The store or the fetcher is null.</exception>
    public ProofProfilePreparation(ProofProfileSet? set, ProofProfileStore store, ProofProfileFetcher fetcher, IProofProfileTools? tools = null, Func<string, long>? free = null,
        ProofProfileWork? work = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(fetcher);

        m_set = set;
        m_store = store;
        m_fetcher = fetcher;
        m_tools = tools ?? new ProofProfileTools();
        m_free = free ?? ProofProfileDisk.Free;
        m_work = work;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Prepares the profile, or finds it held.
    /// </summary>
    /// <param name="progress">Hears how it goes; null: nobody does.</param>
    /// <param name="token">Cancels the preparation.</param>
    /// <param name="use">What the profile is for: only the parts it needs are made.</param>
    /// <returns>The profile with a hold on it, or why there is none; it never throws for what the network, the disk or an archive does.</returns>
    public async Task<ProofProfileAnswer> RunAsync(IProofProfileProgress? progress, CancellationToken token, ProofProfileUse use = ProofProfileUse.Check)
    {
        var report = new ProofProfileReport();
        try
        {
            // On a thread of its own: most of it is reading, writing and waiting for programs.
            return await Task.Run(() => PrepareAsync(use, report, progress, token), CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return Failed(ProofProfileFault.Cancelled, "the preparation was cancelled", report);
        }
        catch (ProofProfileException exception)
        {
            return Failed(exception.Fault, exception.Message, report);
        }
        catch (Exception exception) when (ProofProfileException.IsOfFiles(exception))
        {
            var failure = ProofProfileException.Files("the store's files could not be read or written", exception);
            return Failed(failure.Fault, failure.Message, report);
        }
    }

    #endregion

    #region Tools

    private async Task<ProofProfileAnswer> PrepareAsync(ProofProfileUse use, ProofProfileReport report, IProofProfileProgress? progress, CancellationToken token)
    {
        if (m_set == null)
            throw new ProofProfileException(ProofProfileFault.Platform, $"no Lean toolchain is pinned for {ProofProfilePlatforms.Current}");

        // A store too deep for the toolchain's programs is refused before anything is fetched.
        var parts = m_set.Parts(use);
        foreach (var part in parts.Concat(m_set.Made(use)))
            m_store.EnsureDepth(m_store.LongestPath(part));

        using var entered = await m_store.EnterAsync(() => progress?.Step(ProofProfilePartKind.Toolchain, ProofProfileStage.Wait), token).ConfigureAwait(false);
        progress?.Step(ProofProfilePartKind.Toolchain, ProofProfileStage.Look);
        var held = new Dictionary<ProofProfilePartKind, ProofProfileHeld>();
        foreach (var part in parts)
        {
            token.ThrowIfCancellationRequested();
            if (m_store.Find(part, out var problem) is { } found)
            {
                held[part.Kind] = found;
                continue;
            }

            if (problem != null)
                report.Say($"{part.Kind}: what the store held of it is not whole ({problem}): it is made again");

            Removed(m_store.Drop(part), report);
        }

        // What ended preparations left goes too before the disk is asked for; an archive stays when its part is still to be made.
        var missing = parts.Where(part => !held.ContainsKey(part.Kind)).ToList();
        // What this use has no need of and another one may have is left as it is.
        var others = m_set.Pinned().Where(part => parts.All(needed => needed.Kind != part.Kind)).ToList();
        m_store.Tidy(missing.Concat(others).Select(part => part.Archive).OfType<ProofProfileArchive>());
        var planned = Room(missing, m_set.Made(use), held.Values, report);
        progress?.Planned(planned);
        foreach (var part in missing)
        {
            // A part is made with the toolchain it names: the pinned one, or the revision's own release.
            var toolchain = held.TryGetValue(part.MadeWith, out var lean) ? new ProofLeanSetup { Root = lean.Files } : null;
            held[part.Kind] = await MakeAsync(part, toolchain, report, progress, token).ConfigureAwait(false);
        }

        // A program of a client that was killed may have outlived it (Linux, macOS) and written on meanwhile.
        if (missing.Count > 0)
            m_store.Tidy(others.Select(part => part.Archive).OfType<ProofProfileArchive>());

        var holds = Hold(held.Values);
        Removed(m_store.Sweep(held.Values, others), report);
        return use switch
        {
            ProofProfileUse.Compiled => new ProofProfileAnswer(holds) { Fault = ProofProfileFault.None, Setup = Revision(held), Checker = Checker(held), Report = report },
            ProofProfileUse.Make => new ProofProfileAnswer(holds)
            {
                Fault = ProofProfileFault.None, Setup = new ProofLeanSetup { Root = Toolchain(held).Files }, Report = report,
                Git = held.TryGetValue(ProofProfilePartKind.Git, out var git) ? ProofProfilePaths.Of(git.Files, ProofProfilePartGit.PROGRAM) : null
            },
            _ => new ProofProfileAnswer(holds) { Fault = ProofProfileFault.None, Setup = Setup(held), Report = report }
        };
    }

    /// <summary>Makes one part in a folder of its own and puts it into its place.</summary>
    private async Task<ProofProfileHeld> MakeAsync(ProofProfilePart part, ProofLeanSetup? toolchain, ProofProfileReport report, IProofProfileProgress? progress, CancellationToken token)
    {
        report.At = part.Kind;
        var staged = m_store.Stage();
        try
        {
            var making = new ProofProfileMaking(progress) { Staged = staged, Store = m_store, Fetcher = m_fetcher, Tools = m_tools, Report = report, Toolchain = toolchain };
            var list = await part.MakeAsync(making, token).ConfigureAwait(false);
            var held = await m_store.InstallAsync(part, staged, list, token).ConfigureAwait(false);
            if (part.Archive is { } archive)
                ProofProfileRemoval.Remove(m_store.Folder, m_store.FileOf(archive));

            return held;
        }
        catch
        {
            // The archive stays for the next preparation; what was made of it does not.
            ProofProfileRemoval.Remove(m_store.Folder, staged);
            throw;
        }
    }

    /// <summary>
    /// Holds the volume's free disk to what the missing parts need, with what is put into the store and written beside
    /// it once they are ready: a machine that could not finish the work does not begin it. Replay parts nobody holds
    /// give their disk first, the one used the longest ago first. Gives the bytes that are to be fetched.
    /// </summary>
    private long Room(List<ProofProfilePart> missing, IReadOnlyList<ProofProfilePart> made, IEnumerable<ProofProfileHeld> held, ProofProfileReport report)
    {
        var fetched = missing.Select(part => part.Need(There)).ToList();
        IReadOnlyList<ProofProfileNeed> needs = [.. fetched, .. made.Select(part => part.Need(There))];
        var work = m_work is { IsBeside: true } ? m_work.Bytes : 0;
        if (m_work is { IsBeside: false } && m_free(m_work.Folder) is >= 0 and var there && there < m_work.Bytes + ProofProfileNeed.MARGIN)
        {
            throw new ProofProfileException(ProofProfileFault.Disk,
                $"the volume of the programs' own folder has {there} bytes free, and their work needs {m_work.Bytes}, with {ProofProfileNeed.MARGIN} left free");
        }

        var needed = ProofProfileNeed.Of(needs) + work;
        var free = m_free(m_store.Folder);
        if (free >= 0 && free < needed)
        {
            Removed(ProofProfileKeeping.MakeRoom(m_store, held.Select(part => part.Folder).ToList(), needed, () => m_free(m_store.Folder)), report);
            free = m_free(m_store.Folder);
        }

        if (free >= 0 && free < needed)
        {
            throw new ProofProfileException(ProofProfileFault.Disk,
                $"the store's volume has {free} bytes free, and the profile needs {needed}: {needs.Sum(need => need.Fetch)} to fetch, {needs.Sum(need => need.Held)} to hold, "
                + (work > 0 ? $"{work} for the programs' own folder, " : "")
                + $"the rest while it is unpacked and built, with {ProofProfileNeed.MARGIN} left free");
        }

        return fetched.Sum(need => need.Fetch);
    }

    private long There(ProofProfileArchive archive)
    {
        var file = new FileInfo(m_store.FileOf(archive));
        return file.Exists ? file.Length : 0;
    }

    private List<IDisposable> Hold(IEnumerable<ProofProfileHeld> held)
    {
        var holds = new List<IDisposable>();
        try
        {
            foreach (var part in held)
                holds.Add(m_store.Use(part));

            return holds;
        }
        catch
        {
            holds.ForEach(hold => hold.Dispose());
            throw;
        }
    }

    /// <summary>The Lean items run with, from the parts in their places.</summary>
    private static ProofLeanSetup Setup(IReadOnlyDictionary<ProofProfilePartKind, ProofProfileHeld> held)
    {
        IReadOnlyList<string> tools = [held[ProofProfilePartKind.Which].Files];
        if (!held.TryGetValue(ProofProfilePartKind.Library, out var library))
            return new ProofLeanSetup { Root = held[ProofProfilePartKind.Toolchain].Files, Tools = tools };

        return new ProofLeanSetup
        {
            Root = held[ProofProfilePartKind.Toolchain].Files,
            SearchPath = [.. Modules(library), held[ProofProfilePartKind.Module].Files],
            Profile = library.Files,
            Repl = Path.Combine(held[ProofProfilePartKind.Loop].Files, ProofProfilePartLoop.Program),
            Tools = tools
        };
    }

    /// <summary>The Lean a project of the revision is exported and replayed with: the revision's toolchain and its library.</summary>
    private static ProofLeanSetup Revision(IReadOnlyDictionary<ProofProfilePartKind, ProofProfileHeld> held)
    {
        var toolchain = Toolchain(held);
        var library = held.TryGetValue(ProofProfilePartKind.Cache, out var cache) ? cache : held[ProofProfilePartKind.Library];
        return new ProofLeanSetup { Root = toolchain.Files, SearchPath = [.. Modules(library)], Profile = library.Files };
    }

    /// <summary>The revision's toolchain: its release, or the pinned toolchain when that is the revision's.</summary>
    private static ProofProfileHeld Toolchain(IReadOnlyDictionary<ProofProfilePartKind, ProofProfileHeld> held)
    {
        return held.TryGetValue(ProofProfilePartKind.Release, out var release) ? release : held[ProofProfilePartKind.Toolchain];
    }

    /// <summary>The pinned toolchain, which runs the program of the statement check on the revision's exports.</summary>
    private static ProofLeanSetup Checker(IReadOnlyDictionary<ProofProfilePartKind, ProofProfileHeld> held)
    {
        return new ProofLeanSetup
        {
            Root = held[ProofProfilePartKind.Toolchain].Files,
            Comparator = Path.Combine(held[ProofProfilePartKind.StatementCheck].Files, ProofProfilePartStatementCheck.Program)
        };
    }

    /// <summary>The folders of compiled modules a library has: its own first, then those of its packages, by name.</summary>
    private static IEnumerable<string> Modules(ProofProfileHeld library)
    {
        return library.List.Entries
            .Select(entry => entry.Path.IndexOf(ProofProfileLibrary.MODULES, StringComparison.Ordinal) is >= 0 and var at ? entry.Path[..(at + ProofProfileLibrary.MODULES.Length - 1)] : "")
            .Where(folder => folder.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(folder => folder.Length == ProofProfileLibrary.MODULES.Length - 1 ? 0 : 1)
            .ThenBy(folder => folder, StringComparer.Ordinal)
            .Select(folder => ProofProfilePaths.Of(library.Files, folder));
    }

    private static void Removed(IEnumerable<string> names, ProofProfileReport report)
    {
        foreach (var name in names)
            report.Say($"removed what is no longer needed: {name}");
    }

    private static ProofProfileAnswer Failed(ProofProfileFault fault, string reason, ProofProfileReport report)
    {
        return new ProofProfileAnswer([]) { Fault = fault, Reason = reason, Report = report };
    }

    #endregion
}
