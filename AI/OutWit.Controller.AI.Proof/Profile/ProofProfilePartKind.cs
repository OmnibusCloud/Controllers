namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// The parts of a node's store, those of a profile in the order they are made: each needs the ones before
/// it. A part's record keeps its number, so a new one comes last.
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
    Which,

    /// <summary>The program that runs the comparator's statement check alone, built with the toolchain.</summary>
    StatementCheck,

    /// <summary>The official Lean release of a replay profile's revision, held to the SHA-256 GitHub states for it.</summary>
    Release,

    /// <summary>A replay profile's compiled files of Mathlib, fetched by key from Mathlib's cache and unpacked with the revision's own toolchain.</summary>
    Cache,

    /// <summary>The portable git of Windows, which a machine without a git runs Mathlib's own tool with.</summary>
    Git
}
