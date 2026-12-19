namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What one fetch carries from attempt to attempt.
/// </summary>
/// <param name="archive">The archive.</param>
/// <param name="file">The file it goes to.</param>
/// <param name="received">Told the bytes in the file; null: nobody is told.</param>
internal sealed class ProofProfileFetchRun(ProofProfileArchive archive, string file, Action<long>? received)
{
    #region Properties

    /// <summary>The archive.</summary>
    public ProofProfileArchive Archive { get; } = archive;

    /// <summary>The file it goes to.</summary>
    public string File { get; } = file;

    /// <summary>Told the bytes in the file; null: nobody is told.</summary>
    public Action<long>? Received { get; } = received;

    /// <summary>The bytes taken from the network so far, with those thrown away.</summary>
    public long Taken { get; set; }

    /// <summary>The bytes an earlier fetch had left, as long as this one goes on from them.</summary>
    public long Resumed { get; set; }

    /// <summary>The attempts so far.</summary>
    public int Attempts { get; set; }

    /// <summary>Why the last attempt ended before the end, in words.</summary>
    public string Failure { get; set; } = "";

    /// <summary>How long the server asked to wait; null when it did not.</summary>
    public TimeSpan? Asked { get; set; }

    #endregion
}
