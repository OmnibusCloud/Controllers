namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// What hears how a program goes while it runs: what its tree holds, at every sample, and that the program has
/// written its first output. Called on the runner's thread; it neither blocks nor throws.
/// </summary>
internal interface IProofProcessWatcher
{
    #region Functions

    /// <summary>The program has written something on its standard output for the first time.</summary>
    void Spoke();

    /// <summary>The memory of the tree was sampled.</summary>
    /// <param name="memory">What the platform said of it, in bytes: on Windows the commit the tree was charged.</param>
    void Sampled(long memory);

    #endregion
}
