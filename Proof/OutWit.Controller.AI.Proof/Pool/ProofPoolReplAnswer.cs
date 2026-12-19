namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// One answer of the read-eval-print loop, as the pool reads it: an answer to a command, with
/// the number of the environment the command left; an error of the loop's own; or neither.
/// </summary>
internal sealed class ProofPoolReplAnswer
{
    #region Constants

    /// <summary>The answer of a text that is not one of the loop's answers.</summary>
    public static readonly ProofPoolReplAnswer UNREADABLE = new() { Kind = ProofPoolReplKind.Unreadable };

    #endregion

    #region Properties

    /// <summary>What the answer is.</summary>
    public required ProofPoolReplKind Kind { get; init; }

    /// <summary>The environment the command left, for <see cref="ProofPoolReplKind.Answer"/>; -1 otherwise.</summary>
    public int Env { get; init; } = -1;

    /// <summary>How many messages the answer held.</summary>
    public int Messages { get; init; }

    /// <summary>The loop's own error, for <see cref="ProofPoolReplKind.Refused"/>, cut to a bound; empty otherwise.</summary>
    public string Said { get; init; } = "";

    #endregion
}
