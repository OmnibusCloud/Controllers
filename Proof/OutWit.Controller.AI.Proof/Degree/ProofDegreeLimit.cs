namespace OutWit.Controller.AI.Proof.Degree;

/// <summary>
/// What decided the degree of <c>check</c> on a machine.
/// </summary>
internal enum ProofDegreeLimit
{
    /// <summary>The machine's cores: one process a core.</summary>
    Cores,

    /// <summary>The ceiling of a node, whatever the machine could take.</summary>
    Ceiling,

    /// <summary>The memory available now (Linux, macOS).</summary>
    Memory,

    /// <summary>The commit free now (Windows).</summary>
    Commit,

    /// <summary>The machine itself: its memory is below what one process of the profile needs, now or ever.</summary>
    Machine
}
