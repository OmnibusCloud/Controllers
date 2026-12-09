namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// One copy of a verification as the settlement reads it: its key when it is an answer (it completed); otherwise how its
/// program ended and what it said, or the node's fault when no program ran. Whether the platform bound it to its
/// package, and whether its package had more answers than it was asked for.
/// </summary>
/// <param name="Copy">The copy as the ledger keeps it.</param>
/// <param name="Key">The key of an answer; null for a copy that did not complete.</param>
/// <param name="Execution">How a copy that did not complete ended (<c>crashed</c>, <c>timeout</c>, ...); empty for an answer and for a copy no program ran for.</param>
/// <param name="Message">What a copy that did not complete said, normalised; empty otherwise.</param>
/// <param name="Fault">The node's fault of a copy it did not work on; empty otherwise.</param>
internal sealed record ProofReplayView(ProofReplayCopyData Copy, ProofReplayKey? Key, string Execution, string Message, string Fault)
{
    #region Properties

    /// <summary>Whether it is an answer: it completed.</summary>
    public bool IsAnswer => Key is not null;

    /// <summary>Whether a program ran for it and did not end by itself as one the controller classifies.</summary>
    public bool RanAndFailed => Key is null && Fault.Length == 0 && Execution.Length > 0;

    /// <summary>Whether the platform bound it to its package.</summary>
    public bool Bound => Copy.Bound;

    /// <summary>Whether its package had more answers than it was asked for.</summary>
    public bool Surplus => Copy.Surplus;

    #endregion
}
