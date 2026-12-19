using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Statement;

/// <summary>
/// What a statement check without kernels came to: how the program ended, what that means (<c>passed</c>,
/// <c>statement_mismatch</c>, <c>axioms_refused</c>, or <c>undetermined</c> when it did not complete), the
/// comparator's message of a refusal as <c>lake comparator</c> prints it, the axioms the export refers to when it
/// passed, and what the run cost. A plain internal type.
/// </summary>
internal sealed class ProofStatementCheckResult
{
    #region Properties

    /// <summary>How the program ended, classified: a word of the executions.</summary>
    public required string Execution { get; init; }

    /// <summary>What it came to: <c>passed</c>, <c>statement_mismatch</c>, <c>axioms_refused</c>, or <c>undetermined</c>.</summary>
    public required string Outcome { get; init; }

    /// <summary>The comparator's message, as <c>lake comparator</c> prints it (normalised by the caller); empty for a pass.</summary>
    public string Message { get; init; } = "";

    /// <summary>The axioms the export refers to, sorted, when it passed; null otherwise.</summary>
    public IReadOnlyList<string>? AxiomsUsed { get; init; }

    /// <summary>The program's exit code; null when it did not exit by itself.</summary>
    public int? ExitCode { get; init; }

    /// <summary>The signal it died by; null when none.</summary>
    public int? Signal { get; init; }

    /// <summary>The wall-clock seconds of its tree.</summary>
    public double Seconds { get; init; }

    /// <summary>The peak memory of its tree, as the platform measures it.</summary>
    public long PeakMemory { get; init; }

    /// <summary>The sandbox the program ran in: <c>bwrap</c> or <c>none</c>.</summary>
    public string Sandbox { get; init; } = ProofResultWords.NONE;

    #endregion
}
