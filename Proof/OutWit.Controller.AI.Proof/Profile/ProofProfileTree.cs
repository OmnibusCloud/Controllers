namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What an unpacked folder is held to: how many files it has, their bytes, the longest path below
/// it, and the SHA-256 of the list of its files (<see cref="ProofProfileList"/>).
/// </summary>
internal sealed class ProofProfileTree
{
    #region Properties

    /// <summary>The files, links among them.</summary>
    public required int Files { get; init; }

    /// <summary>The bytes of the files.</summary>
    public required long Bytes { get; init; }

    /// <summary>The length of the longest path below the folder.</summary>
    public required int Longest { get; init; }

    /// <summary>The SHA-256 of the list of the files, in lower-case hex.</summary>
    public required string Sha256 { get; init; }

    #endregion
}
