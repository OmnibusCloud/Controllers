using OutWit.Controller.AI.Proof.Processes;

namespace OutWit.Controller.AI.Proof.Confirm;

/// <summary>
/// Takes the comparator's standard output: a few lines of its own (the kernel it runs, its verdict),
/// kept in order up to a bound; a line past the bound, or too long to read, is counted, and an
/// ending with such a line is one the controller does not know.
/// </summary>
internal sealed class ProofConfirmOutput : IProofProcessSink
{
    #region Constants

    /// <summary>The most lines kept: far above the three of an acceptance.</summary>
    public const int MAX_LINES = 64;

    #endregion

    #region Fields

    private readonly List<string> m_lines = [];

    #endregion

    #region IProofProcessSink

    /// <inheritdoc />
    public void Line(string line)
    {
        if (m_lines.Count < MAX_LINES)
            m_lines.Add(line);
        else
            Unreadable++;
    }

    /// <inheritdoc />
    public void Overlong(long length)
    {
        Unreadable++;
    }

    #endregion

    #region Properties

    /// <summary>The lines kept, in order.</summary>
    public IReadOnlyList<string> Lines => m_lines;

    /// <summary>The lines not kept: past <see cref="MAX_LINES"/>, or too long to read.</summary>
    public long Unreadable { get; private set; }

    #endregion
}
