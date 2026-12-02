namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// Which process path gave an item its result: a pooled process, or a fresh process of its own.
/// Heartbeats are comparable only within one path: a pooled process has already initialised what
/// earlier items touched, so its counts are a little lower and depend on its history.
/// </summary>
internal enum ProofPoolPath
{
    /// <summary>A pooled process, which had imported the profile before, answered for the item.</summary>
    Pool,

    /// <summary>A fresh Lean process ran the item alone.</summary>
    Fresh
}
