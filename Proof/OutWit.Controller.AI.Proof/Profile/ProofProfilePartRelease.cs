namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The official Lean release of a replay profile's revision for this machine's platform: fetched from the
/// release itself, its archive held to the SHA-256 and the size GitHub states for it (the profile carries them),
/// and unpacked without its top folder, within bounds. No list of its files is pinned beforehand, as the
/// <c>check</c> profile's is: the archive's digest is what it is held to, and its files are listed as they are
/// unpacked and held to that list from then on.
/// </summary>
internal sealed class ProofProfilePartRelease : ProofProfilePart
{
    #region Constants

    /// <summary>The most files a release may unpack to: twice what a release of 2026 has.</summary>
    public const int MOST_FILES = 40_000;

    /// <summary>How many times its archive a release may unpack to: a release of 2026 unpacks to about five.</summary>
    public const int MOST_RATIO = 8;

    /// <summary>How many times its archive a release is counted as when the disk is asked for.</summary>
    public const int UNPACKED_RATIO = 6;

    /// <summary>
    /// The longest path below a release's folder: 96 in the releases of Lean 4.35.0, 4.36.0-rc1 and 4.36.0. A store is
    /// held to it before the release is fetched, and to the release's own names once it is unpacked
    /// (<see cref="ProofProfileStore.InstallAsync"/>).
    /// </summary>
    public const int LONGEST = 96;

    /// <summary>The program a release must hold, which a replay runs: its exporter, its checker and its unpacker.</summary>
    private static readonly string[] PROGRAMS = ["lean", "lake", "leanexport", "leanchecker", "leantar"];

    #endregion

    #region Fields

    private readonly ProofProfileReplay m_replay;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the part.
    /// </summary>
    /// <param name="replay">The replay profile.</param>
    public ProofProfilePartRelease(ProofProfileReplay replay)
    {
        ArgumentNullException.ThrowIfNull(replay);

        m_replay = replay;
    }

    #endregion

    #region Functions

    /// <inheritdoc />
    public override async Task<ProofProfileList> MakeAsync(ProofProfileMaking making, CancellationToken token)
    {
        var archive = await making.FetchAsync(this, token).ConfigureAwait(false);
        ProofProfilePartToolchain.Unpack(this, archive, making, MOST_FILES, MostBytes, token);
        var list = making.Verify(this, MostBytes, token);
        var lacking = PROGRAMS.FirstOrDefault(program => !list.Entries.Any(entry => entry.Path == "bin/" + program || entry.Path == "bin/" + program + ".exe"));
        if (lacking != null)
            throw new ProofProfileException(ProofProfileFault.Contents, $"the release of Lean {m_replay.Version} holds no program {lacking}");

        return list;
    }

    /// <inheritdoc />
    public override ProofProfileNeed Need(Func<ProofProfileArchive, long> there)
    {
        return NeedOf(m_replay.Archive.Bytes, there(m_replay.Archive));
    }

    /// <summary>The disk a release needs, by the size of its archive.</summary>
    /// <param name="archive">The archive's bytes.</param>
    /// <param name="there">Those of them that are there already.</param>
    /// <returns>The need.</returns>
    public static ProofProfileNeed NeedOf(long archive, long there = 0)
    {
        var unpacked = archive * UNPACKED_RATIO;
        return new ProofProfileNeed(Math.Max(0, archive - there), unpacked, unpacked);
    }

    #endregion

    #region Properties

    /// <inheritdoc />
    public override ProofProfilePartKind Kind => ProofProfilePartKind.Release;

    /// <inheritdoc />
    public override string Id => m_replay.Version;

    /// <inheritdoc />
    public override string Key => m_replay.Archive.Sha256;

    /// <inheritdoc />
    public override int Longest => LONGEST;

    /// <inheritdoc />
    public override ProofProfileArchive Archive => m_replay.Archive;

    private long MostBytes => m_replay.Archive.Bytes * MOST_RATIO;

    #endregion
}
