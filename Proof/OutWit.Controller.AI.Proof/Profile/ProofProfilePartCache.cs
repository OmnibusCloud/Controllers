namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// A replay profile's compiled files of Mathlib, taken by a node that did not make the profile: every packed
/// file fetched by its key from Mathlib's cache over plain HTTPS, several at a time, each held to the SHA-256 and
/// the size the profile names before anything reads it; unpacked by the revision's own <c>leantar</c>, a few
/// hundred at a time; what Lean does not read removed (<see cref="ProofProfileEnvironment"/>). What is left is
/// read again file by file, and the list of it must be the profile's manifest, whose SHA-256 the profile names:
/// the files Lean will read, and no other. No git, no <c>lake</c> and no tool of Mathlib's runs.
/// </summary>
internal sealed class ProofProfilePartCache : ProofProfilePart
{
    #region Constants

    /// <summary>The folder the packed files are fetched into, beside the part's files; removed before the part is held.</summary>
    public const string PACKED = "ltar";

    /// <summary>How many packed files are fetched at once.</summary>
    public const int AT_ONCE = 16;

    /// <summary>How many packed files one run of the toolchain's program unpacks: their names fit the longest command line of Windows.</summary>
    public const int BATCH = 512;

    /// <summary>How much the packed files of a revision unpack to beside what Lean reads: Mathlib's v4.36.0, 7.0 GB for 6.2 GB.</summary>
    private const double UNPACKED_RATIO = 1.2;

    #endregion

    #region Fields

    private readonly ProofProfileReplay m_replay;
    private readonly ProofProfileLibrary? m_like;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the part.
    /// </summary>
    /// <param name="replay">The replay profile.</param>
    /// <param name="madeWith">The toolchain its files are unpacked with: the revision's release, or the pinned toolchain when that is the revision's.</param>
    /// <param name="like">A library whose figures stand for the revision's while a profile is made and its own are not known; null: they are.</param>
    public ProofProfilePartCache(ProofProfileReplay replay, ProofProfilePartKind madeWith, ProofProfileLibrary? like = null)
    {
        ArgumentNullException.ThrowIfNull(replay);

        m_replay = replay;
        m_like = like;
        MadeWith = madeWith;
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override async Task<ProofProfileList> MakeAsync(ProofProfileMaking making, CancellationToken token)
    {
        var packed = Path.Combine(making.Staged, PACKED);
        Directory.CreateDirectory(packed);
        await FetchAsync(making, packed, token).ConfigureAwait(false);
        Unpack(this, making, packed, [.. m_replay.Packed.Select(file => file.Url + ProofProfileLibrary.PACKED_SUFFIX)], m_replay.Packed.Sum(file => file.Bytes), token);

        var list = making.Verify(this, m_replay.Bytes, token);
        if (list.Sha256 != m_replay.ManifestSha256)
        {
            throw new ProofProfileException(ProofProfileFault.Contents,
                $"the unpacked files are not the profile's manifest: {list.Entries.Count} files of {list.Bytes} bytes, whose list has the SHA-256 {list.Sha256}; "
                + $"the profile names {m_replay.Files} files of {m_replay.Bytes} bytes and {m_replay.ManifestSha256}");
        }

        return list;
    }

    /// <inheritdoc />
    public override ProofProfileNeed Need(Func<ProofProfileArchive, long> there)
    {
        if (m_replay.Files == 0 && m_like != null)
            return Like(m_like);

        var packed = m_replay.Packed.Sum(file => file.Bytes);
        var held = m_replay.Bytes + m_replay.Files * ProofProfileNeed.FILE;
        return new ProofProfileNeed(packed, (long)(m_replay.Bytes * UNPACKED_RATIO) + m_replay.Packed.Count * ProofProfilePartLibrary.FILES_PACKED * ProofProfileNeed.FILE, held);
    }

    /// <inheritdoc />
    public override string? Judge(ProofProfileHeld held)
    {
        return held.List.Sha256 == Key ? null : "its list of files is not the profile's manifest";
    }

    /// <summary>
    /// Unpacks packed files into a part's folder with the toolchain's own program, a batch at a time, removes each
    /// batch as it is done, and then every file Lean does not read.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="making">Where, with what, and who hears of it; its toolchain unpacks.</param>
    /// <param name="packed">The folder of the packed files, beside the part's files.</param>
    /// <param name="names">The packed files' names in that folder.</param>
    /// <param name="bytes">Their bytes, for the progress.</param>
    /// <param name="token">Cancels the unpacking.</param>
    /// <exception cref="ProofProfileException">The toolchain's program failed, or would: a path it would write is too long for it.</exception>
    /// <exception cref="OperationCanceledException">The unpacking was cancelled.</exception>
    public static void Unpack(ProofProfilePart part, ProofProfileMaking making, string packed, IReadOnlyList<string> names, long bytes, CancellationToken token)
    {
        var toolchain = making.Toolchain ?? throw new InvalidOperationException("The files are unpacked with a toolchain.");
        var clock = making.Begin(part, ProofProfileStage.Unpack);
        EnsureDepth(part, making, packed, names);
        var relative = Path.GetRelativePath(making.Files, packed).Replace('\\', '/');
        var peak = 0L;
        var done = 0L;
        foreach (var batch in names.Chunk(BATCH))
        {
            token.ThrowIfCancellationRequested();
            var run = making.Tools.Unpack(toolchain, making.Files, [.. batch.Select(name => relative + "/" + name)], token);
            if (!run.Succeeded)
                throw run.Fault("the compiled files could not be unpacked");

            peak = Math.Max(peak, run.PeakMemory);
            foreach (var name in batch)
            {
                var file = Path.Combine(packed, name);
                done += new FileInfo(file).Length;
                File.Delete(file);
            }

            making.Show(part, ProofProfileStage.Unpack, done, bytes);
        }

        making.Clear(packed, token);
        ProofProfileEnvironment.Prune(making.Files, token);
        making.Report.Add(new ProofProfileStepReport { Part = part.Kind, Stage = ProofProfileStage.Unpack, Seconds = clock.Elapsed.TotalSeconds, Bytes = done, Files = names.Count, PeakMemory = peak });
    }

    #endregion

    #region Tools

    /// <summary>
    /// The disk of files nobody has unpacked yet, by the figures of another library: as they are, until the packed files
    /// are here, and then in the proportion of the packed bytes.
    /// </summary>
    private ProofProfileNeed Like(ProofProfileLibrary like)
    {
        var known = m_replay.Packed.Count > 0;
        var packed = known ? m_replay.Packed.Sum(file => file.Bytes) : like.Archive.Bytes;
        var share = (double)packed / like.Archive.Bytes;
        var files = known ? m_replay.Packed.Count : like.Packed;
        return new ProofProfileNeed(packed, (long)(like.UnpackedBytes * share) + (long)files * ProofProfilePartLibrary.FILES_PACKED * ProofProfileNeed.FILE,
            (long)(like.Tree.Bytes * share) + (long)(like.Tree.Files * share) * ProofProfileNeed.FILE);
    }

    /// <summary>
    /// Holds the store to the revision's own names, which the packed files give as soon as they are here, before any is
    /// unpacked: the figure the store was held to before the fetch is the longest of the revisions measured.
    /// </summary>
    private static void EnsureDepth(ProofProfilePart part, ProofProfileMaking making, string packed, IReadOnlyList<string> names)
    {
        if (!OperatingSystem.IsWindows())
            return;

        var longest = names.Max(name => ProofProfilePacked.Longest(Path.Combine(packed, name)));
        making.Store.EnsureDepth(making.Store.LongestPath(part.Kind, longest, longest + ProofProfilePacked.HASH.Length));
    }

    /// <summary>Fetches every packed file into the folder, several at a time, each held to its pins by the fetcher.</summary>
    private async Task FetchAsync(ProofProfileMaking making, string packed, CancellationToken token)
    {
        var clock = making.Begin(this, ProofProfileStage.Fetch);
        var total = m_replay.Packed.Sum(file => file.Bytes);
        var seen = new long[m_replay.Packed.Count];
        var done = 0L;
        var taken = 0L;
        var options = new ParallelOptions { MaxDegreeOfParallelism = AT_ONCE, CancellationToken = token };
        await Parallel.ForEachAsync(Enumerable.Range(0, m_replay.Packed.Count), options, async (index, ending) =>
        {
            var file = m_replay.Packed[index];
            var archive = new ProofProfileArchive { Url = m_replay.AddressOf(file.Url), Sha256 = file.Sha256, Bytes = file.Bytes, Origins = m_replay.Origins };
            var fetched = await making.Fetcher.FetchAsync(archive, Path.Combine(packed, file.Url + ProofProfileLibrary.PACKED_SUFFIX), have =>
            {
                var before = Interlocked.Exchange(ref seen[index], have);
                making.Show(this, ProofProfileStage.Fetch, Interlocked.Add(ref done, have - before), total);
            }, ending).ConfigureAwait(false);
            Interlocked.Add(ref taken, fetched.Bytes);
        }).ConfigureAwait(false);

        making.Report.Add(new ProofProfileStepReport { Part = Kind, Stage = ProofProfileStage.Fetch, Seconds = clock.Elapsed.TotalSeconds, Bytes = taken, Files = m_replay.Packed.Count });
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override ProofProfilePartKind Kind => ProofProfilePartKind.Cache;

    /// <inheritdoc />
    public override string Id => m_replay.Id;

    /// <inheritdoc />
    public override string Key => m_replay.ManifestSha256;

    /// <inheritdoc />
    public override int Longest => ProofProfileReplay.LONGEST;

    /// <inheritdoc />
    public override int LongestMade => Longest + ProofProfilePacked.HASH.Length;

    /// <inheritdoc />
    public override ProofProfilePartKind MadeWith { get; }

    #endregion
}
