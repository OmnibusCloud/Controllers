namespace OutWit.Controller.AI.Proof.Check;

/// <summary>
/// How Lean's process for one item ended (the <c>execution</c> of a row). A cap or a cancel is an
/// execution outcome, never a verdict.
/// </summary>
internal enum ProofCheckExecution
{
    /// <summary>Lean ended by itself, and what it said can be read.</summary>
    Completed,

    /// <summary>The wall-clock cap ended the whole tree: the item's (its hard cap and five seconds, from the end of the profile's import), or the import's own, and then the cause is a profile that did not load.</summary>
    Timeout,

    /// <summary>The memory cap ended the whole tree.</summary>
    MemoryCap,

    /// <summary>Lean died by a signal or an exception, ended with an exit or said something the controller does not classify, or could not run.</summary>
    Crashed,

    /// <summary>The run was cancelled while Lean ran.</summary>
    Cancelled
}
