namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// A Lean toolchain of one platform, pinned: the official release's archive, and the files it
/// unpacks to.
/// </summary>
internal sealed class ProofProfileToolchain
{
    #region Properties

    /// <summary>The Lean version.</summary>
    public required string Version { get; init; }

    /// <summary>The release's archive: a tar compressed with zstd, everything under one top folder.</summary>
    public required ProofProfileArchive Archive { get; init; }

    /// <summary>The unpacked files, without the top folder.</summary>
    public required ProofProfileTree Tree { get; init; }

    #endregion
}
