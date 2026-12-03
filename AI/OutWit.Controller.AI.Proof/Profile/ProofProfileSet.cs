namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What one profile is made of on one platform, pinned: the toolchain, the library, and the
/// controller's compiled module; the read-eval-print loop and the program the comparator asks are built
/// from the sources the assembly carries.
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

    /// <summary>The parts, in the order they are made.</summary>
    /// <param name="use">What they are needed for.</param>
    /// <returns>The parts.</returns>
    public IReadOnlyList<ProofProfilePart> Parts(ProofProfileUse use = ProofProfileUse.Check)
    {
        return use == ProofProfileUse.Confirm
            ? [new ProofProfilePartToolchain(Toolchain), new ProofProfilePartWhich(Toolchain)]
            :
            [
                new ProofProfilePartToolchain(Toolchain),
                new ProofProfilePartLibrary(Library),
                new ProofProfilePartModule(ModuleSha256, ModuleBytes),
                new ProofProfilePartLoop(Toolchain),
                new ProofProfilePartWhich(Toolchain)
            ];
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

    #endregion
}
