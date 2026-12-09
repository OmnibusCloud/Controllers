using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// What the elaboration and the export of a <c>replay</c> challenge came to: how it ended (<c>completed</c>, or why
/// not), <c>challenge_error</c> with Lean's first error when a module does not elaborate, and the export's file with its
/// identity and the structural pre-check when it was made whole.
/// </summary>
internal sealed class ProofChallengeReplayResult
{
    #region Properties

    /// <summary>How it ended, a word of the documents' executions.</summary>
    public required string Execution { get; init; }

    /// <summary><c>challenge_error</c>, or empty.</summary>
    public string Refusal { get; init; } = "";

    /// <summary>Lean's first error, or why it did not complete, normalised; empty otherwise.</summary>
    public string Message { get; init; } = "";

    /// <summary>The export's file; empty when there is none.</summary>
    public string Path { get; init; } = "";

    /// <summary>The export's SHA-256.</summary>
    public string Sha256 { get; init; } = "";

    /// <summary>The export's size.</summary>
    public long Bytes { get; init; }

    /// <summary>The pre-check of the export; null when there is none.</summary>
    public ProofExportCheckData? Precheck { get; init; }

    /// <summary>The seconds of every process together.</summary>
    public double Seconds { get; init; }

    /// <summary>The largest peak of any process tree; 0 when none was measured.</summary>
    public long PeakMemory { get; init; }

    /// <summary>
    /// The sandbox the programs ran in: <c>bwrap</c> when every program that ran was in our bubblewrap, <c>none</c>
    /// otherwise (and when none ran).
    /// </summary>
    public string Sandbox { get; init; } = ProofResultWords.NONE;

    #endregion
}
