namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// One message of Lean's about an assembled text, as <c>lean --json</c> wrote it: where it stands
/// in the text and what it says, cut to a bound.
/// </summary>
internal sealed class ProofLeanMessage
{
    #region Properties

    /// <summary>Its place among the messages read, from 0.</summary>
    public required int Order { get; init; }

    /// <summary>Its severity.</summary>
    public required ProofLeanSeverity Severity { get; init; }

    /// <summary>The line it starts on (the first line of the text is 1).</summary>
    public required int Line { get; init; }

    /// <summary>The column it starts at, in characters (the first column is 0).</summary>
    public required int Column { get; init; }

    /// <summary>The line it ends on; 0 when Lean gave no end.</summary>
    public int EndLine { get; init; }

    /// <summary>The name of the file it is about, as Lean was given it, cut to a bound.</summary>
    public string FileName { get; init; } = "";

    /// <summary>What it says, cut to <see cref="ProofLeanOutput.TEXT_CAP"/> characters.</summary>
    public required string Text { get; init; }

    /// <summary>Whether its whole text says that Lean's budget of heartbeats was reached.</summary>
    public bool IsBudget { get; init; }

    #endregion
}
