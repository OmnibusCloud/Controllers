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
    #region Constants

    /// <summary>
    /// The longest path, in characters, a store may have on Windows. The programs of a Lean toolchain do
    /// not take the system's long paths, whatever its setting: <c>lean</c> opens no file past 259
    /// characters, and <c>leantar</c>, which writes the library's files and their folders, stops short of
    /// that. 247 is the longest folder Windows makes without long paths, and what both take.
    /// </summary>
    public const int WINDOWS_LONGEST = 247;

    #endregion

    #region Fields

    private readonly ProofProfileSet? m_set;
    private readonly ProofProfileStore m_store;
    private readonly ProofProfileFetcher m_fetcher;
    private readonly IProofProfileTools m_tools;
    private readonly Func<string, long> m_free;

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
    /// <exception cref="ArgumentNullException">The store or the fetcher is null.</exception>
    public ProofProfilePreparation(ProofProfileSet? set, ProofProfileStore store, ProofProfileFetcher fetcher, IProofProfileTools? tools = null, Func<string, long>? free = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(fetcher);

        m_set = set;
        m_store = store;
        m_fetcher = fetcher;
        m_tools = tools ?? new ProofProfileTools();
        m_free = free ?? ProofProfileDisk.Free;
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

        var parts = m_set.Parts(use);
        Depth(parts);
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
        var planned = Room(missing, held.Values, report);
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
            ProofProfileUse.Make => new ProofProfileAnswer(holds) { Fault = ProofProfileFault.None, Setup = new ProofLeanSetup { Root = Toolchain(held).Files }, Report = report },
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

    /// <summary>On Windows, the programs of the toolchain open no path past a length: a store too deep is refused before anything is fetched.</summary>
    private void Depth(IReadOnlyList<ProofProfilePart> parts)
    {
        if (!OperatingSystem.IsWindows())
            return;

        var longest = parts.Max(m_store.LongestPath);
        if (longest > WINDOWS_LONGEST)
        {
            throw new ProofProfileException(ProofProfileFault.PathTooLong,
                $"the store's folder is too deep: its own path has {m_store.Folder.Length} characters, the longest path in it would have {longest}, and Lean's programs take none past {WINDOWS_LONGEST} on Windows");
        }
    }

    /// <summary>
    /// Holds the volume's free disk to what the missing parts need; replay parts nobody holds give their disk first,
    /// the one used the longest ago first. Gives the bytes that are to be fetched.
    /// </summary>
    private long Room(List<ProofProfilePart> missing, IEnumerable<ProofProfileHeld> held, ProofProfileReport report)
    {
        var needs = missing.Select(part => part.Need(There)).ToList();
        var needed = ProofProfileNeed.Of(needs);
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
                + $"the rest while it is unpacked and built, with {ProofProfileNeed.MARGIN} left free");
        }

        return needs.Sum(need => need.Fetch);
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
