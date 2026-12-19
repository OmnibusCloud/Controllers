namespace OutWit.Controller.AI.Proof.Tests.Replay.Real;

/// <summary>
/// What a scan of an export found (<see cref="ProofReplayDoctor"/>): the names by their indices, the line
/// (from 1) and the text of each declaration asked for, the expressions that are constants asked for
/// (without universe levels), and the count of expressions.
/// </summary>
internal sealed class ProofReplayScan
{
    #region Properties

    /// <summary>The names by their indices, the anonymous name at 0.</summary>
    public Dictionary<long, string> Names { get; } = new() { [0] = "" };

    /// <summary>The line of each declaration asked for, from 1.</summary>
    public Dictionary<string, long> Lines { get; } = new(StringComparer.Ordinal);

    /// <summary>The text of each declaration asked for.</summary>
    public Dictionary<string, string> Texts { get; } = new(StringComparer.Ordinal);

    /// <summary>The expression of each constant asked for, without universe levels.</summary>
    public Dictionary<string, long> Constants { get; } = new(StringComparer.Ordinal);

    /// <summary>The expressions of the export.</summary>
    public long Expressions { get; set; }

    #endregion
}
