namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// The severity of a message of Lean's, as <c>lean --json</c> writes it.
/// </summary>
internal enum ProofLeanSeverity
{
    /// <summary><c>information</c>: what a command says, among them the controller's report.</summary>
    Information,

    /// <summary><c>warning</c>: among them every use of <c>sorry</c>.</summary>
    Warning,

    /// <summary><c>error</c>: an error of the parser, the elaborator or the kernel.</summary>
    Error
}
