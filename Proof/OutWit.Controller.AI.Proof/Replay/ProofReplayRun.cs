using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Replay;

/// <summary>
/// How one program of a verification ran: how the process ended (read through the programs of
/// ours that stood between), what it printed, its execution and outcome as the program's table of
/// endings classifies them, its last message as kept (not yet normalised), the sandbox it ran in, and
/// its standard output as kept.
/// </summary>
internal sealed class ProofReplayRun
{
    #region Properties

    /// <summary>How the program ended.</summary>
    public required ProofProcessResult Process { get; init; }

    /// <summary>Its execution: a word of the documents.</summary>
    public required string Execution { get; init; }

    /// <summary>Its outcome: a word of the documents; <c>undetermined</c> unless it completed.</summary>
    public required string Outcome { get; init; }

    /// <summary>The message that decided, as the program wrote it.</summary>
    public required string Message { get; init; }

    /// <summary>The sandbox word: <c>bwrap</c> or <c>none</c>.</summary>
    public required string Sandbox { get; init; }

    /// <summary>The lines of standard output the program wrote, as kept.</summary>
    public IReadOnlyList<string> Output { get; init; } = [];

    #endregion
}
