namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// Hears how a preparation goes: what it will fetch in all, the step it is at, and how far the
/// step is, in bytes. Called from the thread that prepares, often during a step: it must be quick.
/// An exception it throws ends the preparation.
/// </summary>
internal interface IProofProfileProgress
{
    #region Functions

    /// <summary>What the preparation will fetch, once it knows what is missing: 0 when everything is held.</summary>
    /// <param name="bytes">The bytes, without those an earlier preparation left.</param>
    void Planned(long bytes);

    /// <summary>A step begins.</summary>
    /// <param name="part">The part.</param>
    /// <param name="stage">What is done with it.</param>
    void Step(ProofProfilePartKind part, ProofProfileStage stage);

    /// <summary>How far the current step is.</summary>
    /// <param name="part">The part.</param>
    /// <param name="stage">What is done with it.</param>
    /// <param name="done">The bytes done: fetched (with those an earlier preparation left), unpacked, or read.</param>
    /// <param name="total">The bytes in all.</param>
    void Bytes(ProofProfilePartKind part, ProofProfileStage stage, long done, long total);

    #endregion
}
