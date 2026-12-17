namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// A publisher's release for one platform, pinned: its archive, and the files it unpacks to. A Lean toolchain, or the
/// portable git of Windows.
/// </summary>
internal sealed class ProofProfileToolchain
{
    #region Properties

    /// <summary>The release's version.</summary>
    public required string Version { get; init; }

    /// <summary>The release's archive: Lean's is a tar compressed with zstd, everything under one top folder; git's a zip without one.</summary>
    public required ProofProfileArchive Archive { get; init; }

    /// <summary>The unpacked files, without the top folder where there is one.</summary>
    public required ProofProfileTree Tree { get; init; }

    #endregion
}
