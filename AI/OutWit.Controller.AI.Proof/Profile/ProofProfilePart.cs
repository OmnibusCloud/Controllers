namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// One part of a profile: what it is, by its key, and how it is made when the store does not hold
/// it.
/// </summary>
internal abstract class ProofProfilePart
{
    #region Functions

    /// <summary>
    /// Makes the part's files.
    /// </summary>
    /// <param name="making">Where, with what, and who hears of it.</param>
    /// <param name="token">Cancels the work.</param>
    /// <returns>The list of the files, as they were read from the disk after they were made; held to what is pinned of it.</returns>
    /// <exception cref="ProofProfileException">The part could not be made.</exception>
    /// <exception cref="OperationCanceledException">The work was cancelled.</exception>
    public abstract Task<ProofProfileList> MakeAsync(ProofProfileMaking making, CancellationToken token);

    /// <summary>
    /// The disk the part needs to be made.
    /// </summary>
    /// <param name="there">The bytes of an archive that are there already.</param>
    /// <returns>The need.</returns>
    public abstract ProofProfileNeed Need(Func<ProofProfileArchive, long> there);

    /// <summary>
    /// Looks at a part the store found by its key, beyond the sizes of its files.
    /// </summary>
    /// <param name="held">The part.</param>
    /// <returns>Why it is not taken, in words; null when it is.</returns>
    public virtual string? Judge(ProofProfileHeld held)
    {
        return null;
    }

    #endregion

    #region Properties

    /// <summary>Which part it is.</summary>
    public abstract ProofProfilePartKind Kind { get; }

    /// <summary>A label for people.</summary>
    public abstract string Id { get; }

    /// <summary>What the part is, exactly: 64 hexadecimal digits.</summary>
    public abstract string Key { get; }

    /// <summary>The length of the longest path below the part's files: as it is pinned, or the longest one measured when the part's own names are not known yet.</summary>
    public abstract int Longest { get; }

    /// <summary>The length of the longest path a program of the toolchain writes below the part's files while they are made: the same, but for what is removed again.</summary>
    public virtual int LongestMade => Longest;

    /// <summary>The archive the part is made from; null when it is built, or made from many files.</summary>
    public virtual ProofProfileArchive? Archive => null;

    /// <summary>The part whose toolchain its files are made with: the pinned toolchain, but for a replay revision's own files.</summary>
    public virtual ProofProfilePartKind MadeWith => ProofProfilePartKind.Toolchain;

    #endregion
}
