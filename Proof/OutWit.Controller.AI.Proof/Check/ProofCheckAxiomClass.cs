namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// The class of the axioms that refused an item (<see cref="ProofCheckVerdict.AxiomsRefused"/>).
/// </summary>
internal enum ProofCheckAxiomClass
{
    /// <summary>No axiom refused the item.</summary>
    None,

    /// <summary>At least one axiom that a native evaluation did not leave: an axiom of the text's own, or of a library.</summary>
    Custom,

    /// <summary>Every refused axiom stands for a native evaluation (<c>native_decide</c>, <c>Lean.ofReduceBool</c>): the proof trusts the compiler.</summary>
    Native
}
