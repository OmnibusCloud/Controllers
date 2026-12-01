using System.Text;
using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Lean;

/// <summary>
/// Keeps what Lean says while it builds the controller's own module, up to a bound: a build
/// that fails says why there.
/// </summary>
internal sealed class ProofLeanPreludeLines : IProofProcessSink
{
    #region Constants

    private const int CAP = 16 << 10;

    #endregion

    #region Fields

    private readonly StringBuilder m_text = new();

    #endregion

    #region Functions

    /// <inheritdoc />
    public void Line(string line)
    {
        if (m_text.Length < CAP)
            m_text.Append(line.Length > CAP ? line[..CAP] : line).Append('\n');
    }

    /// <inheritdoc />
    public void Overlong(long length)
    {
        if (m_text.Length < CAP)
            m_text.Append("(a line of ").Append(length).Append(" bytes)\n");
    }

    #endregion

    #region Properties

    /// <summary>What Lean said, line by line.</summary>
    public string Text => m_text.ToString();

    #endregion
}
