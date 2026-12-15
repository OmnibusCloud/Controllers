namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What one profile is made of on one platform, pinned: the toolchain, the library, and the
/// controller's compiled module; the read-eval-print loop, the program the comparator asks and the program of
/// the statement check are built from the sources the assembly carries. A replay profile of another revision may
/// stand beside it: its release and its library, from the profile's document.
/// </summary>
internal sealed class ProofProfileSet
{
    #region Functions

    /// <summary>
    /// The <c>check</c> profile on a platform.
    /// </summary>
    /// <param name="platform">The platform, as a runtime identifier.</param>
    /// <returns>The set; null when no toolchain is pinned for the platform.</returns>
    public static ProofProfileSet? Check(string platform)
    {
        return ProofProfilePins.Toolchain(platform) is { } toolchain
            ? new ProofProfileSet { Toolchain = toolchain, Library = ProofProfilePins.Library, ModuleSha256 = ProofProfilePins.MODULE_SHA256, ModuleBytes = ProofProfilePins.MODULE_BYTES }
            : null;
    }

    /// <summary>
    /// The same set with a replay profile beside it: what a project of the profile's revision is exported and
    /// replayed with.
    /// </summary>
    /// <param name="replay">The replay profile; null: the revision is the <c>check</c> profile's.</param>
    /// <returns>The set.</returns>
    public ProofProfileSet With(ProofProfileReplay? replay)
    {
        return new ProofProfileSet { Toolchain = Toolchain, Library = Library, ModuleSha256 = ModuleSha256, ModuleBytes = ModuleBytes, Replay = replay };
    }

    /// <summary>The parts, in the order they are made.</summary>
    /// <param name="use">What they are needed for.</param>
    /// <returns>The parts.</returns>
    public IReadOnlyList<ProofProfilePart> Parts(ProofProfileUse use = ProofProfileUse.Check)
    {
        return use switch
        {
            ProofProfileUse.Confirm => [new ProofProfilePartToolchain(Toolchain), new ProofProfilePartWhich(Toolchain)],
            ProofProfileUse.Compiled => [new ProofProfilePartToolchain(Toolchain), new ProofProfilePartStatementCheck(Toolchain), .. Revision()],
            ProofProfileUse.Make => [Release()],
            _ =>
            [
                new ProofProfilePartToolchain(Toolchain),
                new ProofProfilePartLibrary(Library),
                new ProofProfilePartModule(ModuleSha256, ModuleBytes),
                new ProofProfilePartLoop(Toolchain),
                new ProofProfilePartWhich(Toolchain)
            ]
        };
    }

    /// <summary>The parts a use puts into the store after its own are ready: the compiled files of the revision whose replay profile is made.</summary>
    /// <param name="use">The use.</param>
    /// <returns>The parts, which have no key yet.</returns>
    public IReadOnlyList<ProofProfilePart> Made(ProofProfileUse use)
    {
        return use == ProofProfileUse.Make && Replay != null ? [new ProofProfilePartCache(Replay, ProofProfilePartKind.Release)] : [];
    }

    /// <summary>Every part of the pinned profile, whatever it is needed for: what a preparation of one use leaves to the others.</summary>
    /// <returns>The parts.</returns>
    public IReadOnlyList<ProofProfilePart> Pinned()
    {
        return [.. Parts(), new ProofProfilePartStatementCheck(Toolchain)];
    }

    #endregion

    #region Tools

    /// <summary>
    /// The parts of the revision a project is exported and replayed on: its release, unless it is the pinned
    /// toolchain, and its compiled files of Mathlib, unless they are the <c>check</c> profile's.
    /// </summary>
    private IEnumerable<ProofProfilePart> Revision()
    {
        if (Replay == null)
        {
            yield return new ProofProfilePartLibrary(Library);
            yield break;
        }

        var own = !IsPinned(Replay);
        if (own)
            yield return new ProofProfilePartRelease(Replay);

        if (string.Equals(Replay.ManifestSha256, Library.Tree.Sha256, StringComparison.Ordinal))
            yield return new ProofProfilePartLibrary(Library);
        else
            yield return new ProofProfilePartCache(Replay, own ? ProofProfilePartKind.Release : ProofProfilePartKind.Toolchain);
    }

    /// <summary>The revision's toolchain: its release, or the pinned toolchain when that is the revision's.</summary>
    private ProofProfilePart Release()
    {
        return Replay == null || IsPinned(Replay) ? new ProofProfilePartToolchain(Toolchain) : new ProofProfilePartRelease(Replay);
    }

    private bool IsPinned(ProofProfileReplay replay)
    {
        return string.Equals(replay.Archive.Sha256, Toolchain.Archive.Sha256, StringComparison.Ordinal);
    }

    #endregion

    #region Properties

    /// <summary>The toolchain of the platform.</summary>
    public required ProofProfileToolchain Toolchain { get; init; }

    /// <summary>The library.</summary>
    public required ProofProfileLibrary Library { get; init; }

    /// <summary>The SHA-256 of the controller's own Lean module as the toolchain compiles it.</summary>
    public required string ModuleSha256 { get; init; }

    /// <summary>The size of the compiled module.</summary>
    public required long ModuleBytes { get; init; }

    /// <summary>The replay profile beside the pinned one; null when there is none.</summary>
    public ProofProfileReplay? Replay { get; init; }

    #endregion
}
