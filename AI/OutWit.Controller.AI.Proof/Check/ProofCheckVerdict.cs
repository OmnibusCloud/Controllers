namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// What Lean's elaboration of one item came to (the <c>verdict</c> of a row). Defined only for an
/// execution that completed; otherwise <see cref="Undetermined"/>.
/// </summary>
internal enum ProofCheckVerdict
{
    /// <summary>The solution elaborated without an error, rests on the permitted axioms only, and states the challenge.</summary>
    Accepted,

    /// <summary>Lean reported an error about the solution (the elaborator's or the kernel's).</summary>
    Rejected,

    /// <summary>The solution elaborated, and rests on <c>sorryAx</c>.</summary>
    Incomplete,

    /// <summary>The solution rests on an axiom outside the permitted ones.</summary>
    AxiomsRefused,

    /// <summary>The solution's theorem does not state the challenge (another type or other universe parameters, or no theorem).</summary>
    StatementMismatch,

    /// <summary>The challenge itself does not elaborate on the profile.</summary>
    ChallengeError,

    /// <summary>The solution reached its budget of heartbeats.</summary>
    Budget,

    /// <summary>No verdict: the execution did not complete, or Lean's messages do not say.</summary>
    Undetermined
}
