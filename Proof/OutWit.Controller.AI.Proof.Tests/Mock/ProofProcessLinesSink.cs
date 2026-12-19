using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// Keeps every line a run hands on, and the lengths of the lines it could not read.
/// </summary>
internal sealed class ProofProcessLinesSink : IProofProcessSink
{
    #region Functions

    /// <inheritdoc />
    public void Line(string line)
    {
        Lines.Add(line);
    }

    /// <inheritdoc />
    public void Overlong(long length)
    {
        Overlongs.Add(length);
    }

    #endregion

    #region Properties

    /// <summary>The lines, in order.</summary>
    public List<string> Lines { get; } = [];

    /// <summary>The lengths of the lines past the line cap.</summary>
    public List<long> Overlongs { get; } = [];

    #endregion
}
