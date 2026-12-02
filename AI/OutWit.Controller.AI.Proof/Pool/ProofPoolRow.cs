using OutWit.Controller.AI.Proof.Check;

namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// One item's result from the pool: the verdict and the execution, which path gave them, and how
/// the item's turn in the pool ended. Every item of a run has exactly one row.
/// </summary>
internal sealed class ProofPoolRow
{
    #region Properties

    /// <summary>The item's place in the run, from 0.</summary>
    public required int Index { get; init; }

    /// <summary>
    /// The result. On the pool path its seconds are those from the item's command to the answer,
    /// and its memory is what the pooled process alone held after the answer; on the fresh path
    /// they are the fresh process's own.
    /// </summary>
    public required ProofCheckResult Result { get; init; }

    /// <summary>The path that gave the result.</summary>
    public required ProofPoolPath Path { get; init; }

    /// <summary><see cref="ProofPoolEnding.Answered"/> when a pooled process gave the result; otherwise why the item ran fresh, or was cancelled.</summary>
    public required ProofPoolEnding Ending { get; init; }

    #endregion
}
