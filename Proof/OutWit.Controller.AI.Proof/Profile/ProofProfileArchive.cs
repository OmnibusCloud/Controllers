namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// An archive a node fetches, pinned: where it is, its SHA-256 and its size, and the hosts its bytes
/// may come from.
/// </summary>
internal sealed class ProofProfileArchive
{
    #region Properties

    /// <summary>The archive's address.</summary>
    public required string Url { get; init; }

    /// <summary>The archive's SHA-256, in lower-case hex.</summary>
    public required string Sha256 { get; init; }

    /// <summary>The archive's size, in bytes: no more is taken from the address.</summary>
    public required long Bytes { get; init; }

    /// <summary>Where the bytes may come from: the address's own host, and those it redirects downloads to.</summary>
    public ProofProfileOrigins Origins { get; init; } = ProofProfileOrigins.GitHub;

    #endregion
}
