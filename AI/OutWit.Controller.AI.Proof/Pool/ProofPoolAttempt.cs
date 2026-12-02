using OutWit.Controller.AI.Proof.Check;

namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// One pooled process's turn at one item, or at its import: how it ended, the result when its
/// answer gave one, and what it cost.
/// </summary>
internal sealed class ProofPoolAttempt
{
    #region Properties

    /// <summary>How the turn ended.</summary>
    public required ProofPoolEnding Ending { get; init; }

    /// <summary>The result, when the answer was read (also one without a verdict); null otherwise.</summary>
    public ProofCheckResult? Result { get; init; }

    /// <summary>The seconds from the command to the answer, or to the end of the turn.</summary>
    public double Seconds { get; init; }

    /// <summary>What the process alone held after the answer, in bytes; 0 when not read.</summary>
    public long Private { get; init; }

    /// <summary>What went wrong, in words: the loop's own error, the end of standard error of a process that ended; empty when nothing did.</summary>
    public string Said { get; init; } = "";

    #endregion
}
