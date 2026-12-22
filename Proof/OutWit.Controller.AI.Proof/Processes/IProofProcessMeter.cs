namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// What measures a program's tree beside the tree itself, and keeps the record of a cap of the
/// platform's that acted: on Linux the systemd scope the tree runs in (its memory, and the kernel's
/// count of the processes it ended at the scope's cap) or the tree's processes found by their
/// parents, on Windows the machine's free commit, on macOS the physical footprint of the group. A run
/// without one measures the tree as the tree does (<see cref="ProofProcessTree.SampleMemory"/>).
/// </summary>
internal interface IProofProcessMeter
{
    /// <summary>
    /// The tree's memory now, in bytes, as the platform measures it; 0 when unknown. Called at
    /// every sample while the program runs; what it reads of the platform's caps it keeps.
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <returns>The memory.</returns>
    long Sample(ProofProcessTree tree);

    /// <summary>
    /// Called once the program has ended, before what it left is ended: the last record of the
    /// platform's caps is read. Never throws.
    /// </summary>
    /// <param name="tree">The tree.</param>
    void Ended(ProofProcessTree tree);

    /// <summary>Ends what is left of the tree where the tree's own kill does not reach. Never throws.</summary>
    void Sweep();

    /// <summary>
    /// Whether a cap of the platform ended the tree, or asks for it to be ended (on Windows the
    /// machine's free commit below its floor).
    /// </summary>
    bool CapActed { get; }

    /// <summary>The largest memory the meter saw, in bytes; 0 when none.</summary>
    long Peak { get; }

    /// <summary>
    /// Whether the meter measures another figure than the tree does, so that the peak the tree's own system tells of
    /// (<see cref="ProofProcessTree.PeakMemory"/>) is not the run's.
    /// </summary>
    bool IsOwnMeasure => false;
}
