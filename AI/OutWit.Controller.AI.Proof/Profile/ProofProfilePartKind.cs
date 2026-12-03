namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The parts a profile is made of on a node, in the order they are made: each needs the ones before
/// it.
/// </summary>
internal enum ProofProfilePartKind
{
    /// <summary>The official Lean release of the machine's platform.</summary>
    Toolchain,

    /// <summary>Mathlib's compiled files.</summary>
    Library,

    /// <summary>The controller's own Lean module, built with the toolchain.</summary>
    Module,

    /// <summary>The read-eval-print loop a pooled process runs, built with the toolchain.</summary>
    Loop,

    /// <summary>The program <c>which</c> the toolchain's comparator asks, built with the toolchain.</summary>
    Which
}
