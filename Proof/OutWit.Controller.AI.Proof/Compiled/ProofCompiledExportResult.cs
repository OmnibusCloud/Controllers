using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Statement;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// What the export of a project's compiled files came to: how the copy ended, a refusal (<c>load_error</c>, a code of
/// the pre-check) or none, the export's file and identity, the pre-check's verdict and counts, the statement check's
/// result, and what each step cost. A plain internal type.
/// </summary>
internal sealed class ProofCompiledExportResult
{
    #region Properties

    /// <summary>How the copy ended: <c>completed</c> when the export, its pre-check and its statement check ran to their ends (whatever they found).</summary>
    public required string Execution { get; init; }

    /// <summary><c>load_error</c>, a code of the pre-check, or empty.</summary>
    public string Refusal { get; init; } = "";

    /// <summary>Why it ended as it did, normalised; empty when it completed without a refusal.</summary>
    public string Message { get; init; } = "";

    /// <summary>The export's file; empty when none was written whole.</summary>
    public string Path { get; init; } = "";

    /// <summary>The export's SHA-256, in lower-case hex; empty when none was written whole.</summary>
    public string Sha256 { get; init; } = "";

    /// <summary>The export's size, in bytes.</summary>
    public long Bytes { get; init; }

    /// <summary>The pre-check's verdict and counts; null when it did not run.</summary>
    public ProofExportCheckData? Precheck { get; init; }

    /// <summary>The statement check; null when it did not run.</summary>
    public ProofStatementCheckResult? Check { get; init; }

    /// <summary>What each step cost, in order.</summary>
    public IReadOnlyList<ProofCompiledStep> Steps { get; init; } = [];

    /// <summary>The sandbox the exporter ran in: <c>bwrap</c> or <c>none</c>.</summary>
    public string Sandbox { get; init; } = ProofResultWords.NONE;

    #endregion
}
