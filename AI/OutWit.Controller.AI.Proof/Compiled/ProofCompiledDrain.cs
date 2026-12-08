using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Compiled;

/// <summary>
/// Takes a program's standard output and keeps nothing of it: the programs of the compiled form say what counts on
/// their standard error and in their exit code. The lines are counted.
/// </summary>
internal sealed class ProofCompiledDrain : IProofProcessSink
{
    #region IProofProcessSink

    /// <inheritdoc />
    public void Line(string line)
    {
        Lines++;
    }

    /// <inheritdoc />
    public void Overlong(long length)
    {
        Lines++;
    }

    #endregion

    #region Properties

    /// <summary>The lines the program wrote.</summary>
    public long Lines { get; private set; }

    #endregion
}
