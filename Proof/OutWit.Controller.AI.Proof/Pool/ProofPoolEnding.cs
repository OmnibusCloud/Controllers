namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// How an item's turn in the pool ended: answered by a pooled process, or why it was not, in
/// which case the item ran in a fresh process (the pooled process, when there was one, is ended
/// and replaced), or was cancelled.
/// </summary>
internal enum ProofPoolEnding
{
    /// <summary>A pooled process answered, and its answer gave the item its result.</summary>
    Answered,

    /// <summary>The pooled process did not answer within the item's hard cap and five seconds: the watchdog ended it.</summary>
    TimedOut,

    /// <summary>The pooled process passed the pool's memory cap: it was ended.</summary>
    MemoryCapped,

    /// <summary>The pooled process ended while it held the item: a crash, or an end from outside.</summary>
    Exited,

    /// <summary>What the pooled process answered could not be read: not one JSON object, or past a bound.</summary>
    Unreadable,

    /// <summary>The pooled program answered with an error of its own instead of Lean's messages.</summary>
    Refused,

    /// <summary>The answer was read and gave no result: no report, a report that is not the item's, two at its place. Of an import: the process did not show what the header gives.</summary>
    Undetermined,

    /// <summary>The item's nonce or its command could not be written to the pooled process.</summary>
    NotSent,

    /// <summary>No pooled process could import the item's header: the item ran in a fresh process.</summary>
    NotImported,

    /// <summary>The item carries a memory cap of its own, which a pooled process holding the profile cannot take: it ran in a fresh process.</summary>
    OwnMemoryCap,

    /// <summary>The run was cancelled before the item had its result.</summary>
    Cancelled
}
