namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What a profile is prepared for: which of its parts are needed.
/// </summary>
internal enum ProofProfileUse
{
    /// <summary>Items and challenges are elaborated and exported: every part.</summary>
    Check,

    /// <summary>Two exports are judged: the toolchain and the program its comparator asks. No library, so a machine that cannot hold one can do it.</summary>
    Confirm,

    /// <summary>
    /// A project's compiled files are exported and replayed on their revision: the revision's toolchain and library (the
    /// <c>check</c> profile's, or a replay profile's), and the pinned toolchain with the program of the statement check.
    /// </summary>
    Compiled,

    /// <summary>
    /// A replay profile is made with Mathlib's own tool: the revision's toolchain, whose programs make it, and the
    /// portable git where the machine has none.
    /// </summary>
    Make
}
