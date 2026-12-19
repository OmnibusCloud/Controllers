namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// What hears how a run of the pool goes, on the threads of its processes: an item sent to a
/// pooled process, and an item that has its row.
/// </summary>
internal interface IProofPoolProgress
{
    #region Functions

    /// <summary>An item's command was written to a pooled process, which now holds it.</summary>
    /// <param name="process">The pooled process's number on the machine.</param>
    /// <param name="index">The item's place in the run.</param>
    void Sent(int process, int index);

    /// <summary>An item has its row.</summary>
    /// <param name="row">The row.</param>
    void Done(ProofPoolRow row);

    #endregion
}
