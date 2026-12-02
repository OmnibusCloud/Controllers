namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// What an answer of the read-eval-print loop is.
/// </summary>
internal enum ProofPoolReplKind
{
    /// <summary>An answer to a command: <c>{"env": n, "messages": [...], ...}</c>.</summary>
    Answer,

    /// <summary>An error of the loop's own: <c>{"message": "..."}</c> (a command it could not read, an environment it does not have, an exception of its own).</summary>
    Refused,

    /// <summary>Neither: not one JSON object of either form, or past a bound.</summary>
    Unreadable
}
