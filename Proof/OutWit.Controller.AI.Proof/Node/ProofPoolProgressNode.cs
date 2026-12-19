using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Pool;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>Tells a share's picture of the items a pool has answered for.</summary>
internal sealed class ProofPoolProgressNode : IProofPoolProgress
{
    #region Fields

    private readonly ProofNodeProgress m_progress;

    #endregion

    #region Constructors

    /// <summary>Makes it.</summary>
    /// <param name="progress">The picture.</param>
    public ProofPoolProgressNode(ProofNodeProgress progress)
    {
        m_progress = progress;
    }

    #endregion

    #region IProofPoolProgress

    /// <inheritdoc />
    public void Sent(int process, int index)
    {
    }

    /// <inheritdoc />
    public void Done(ProofPoolRow row)
    {
        // A cancel gives the items it met a row too: nothing of them was worked on.
        if (row.Ending != ProofPoolEnding.Cancelled)
            m_progress.Checked(export: row.Result.Verdict == ProofCheckVerdict.Accepted);
    }

    #endregion
}
