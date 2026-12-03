namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What a fetch came to: the archive is in its file, whole and of the pinned SHA-256.
/// </summary>
internal sealed class ProofProfileFetched
{
    #region Properties

    /// <summary>The bytes this fetch took from the network, with those of attempts that were thrown away.</summary>
    public required long Bytes { get; init; }

    /// <summary>The bytes an earlier fetch had left in the file, which this one went on from; 0 when there were none, or when the server gave the file from its start.</summary>
    public required long Resumed { get; init; }

    /// <summary>How many requests were made, redirects not counted; 0 when the file was there whole.</summary>
    public required int Attempts { get; init; }

    #endregion
}
