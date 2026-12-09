using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Challenge;

/// <summary>
/// What the programs of one copy of a challenge's export cost together, and the sandbox they ran in: <c>bwrap</c> only
/// when every program that ran was in our bubblewrap.
/// </summary>
internal sealed class ProofChallengeCost
{
    #region Fields

    private bool m_ran;
    private bool m_outside;

    #endregion

    #region Functions

    /// <summary>Counts a program that ran.</summary>
    /// <param name="seconds">Its seconds.</param>
    /// <param name="peak">The peak of its tree, in bytes; 0 when none was measured.</param>
    /// <param name="sandbox">The sandbox it ran in.</param>
    public void Add(double seconds, long peak, string sandbox)
    {
        Seconds += seconds;
        Peak = Math.Max(Peak, peak);
        m_ran = true;
        m_outside |= sandbox != ProofResultWords.BWRAP;
    }

    /// <summary>A copy that ends here, with what its programs cost.</summary>
    /// <param name="execution">How it ended.</param>
    /// <param name="message">Why, normalised; empty: nothing to say.</param>
    /// <param name="refusal"><c>challenge_error</c>, or empty.</param>
    /// <param name="precheck">The pre-check of an export that was refused; null: none.</param>
    /// <returns>The result.</returns>
    public ProofChallengeReplayResult Of(string execution, string message = "", string refusal = "", ProofExportCheckData? precheck = null)
    {
        return new ProofChallengeReplayResult
        {
            Execution = execution, Message = message, Refusal = refusal, Precheck = precheck, Seconds = Seconds, PeakMemory = Peak, Sandbox = Sandbox
        };
    }

    /// <summary>A copy that made its export, with what its programs cost.</summary>
    /// <param name="export">The export.</param>
    /// <returns>The result.</returns>
    public ProofChallengeReplayResult Exported(ProofLeanExportResult export)
    {
        return new ProofChallengeReplayResult
        {
            Execution = ProofResultWords.COMPLETED, Path = export.Path, Sha256 = export.Sha256, Bytes = export.Bytes, Precheck = export.Precheck, Seconds = Seconds, PeakMemory = Peak,
            Sandbox = Sandbox
        };
    }

    #endregion

    #region Properties

    /// <summary>The seconds of every program together.</summary>
    public double Seconds { get; private set; }

    /// <summary>The largest peak of any program's tree; 0 when none was measured.</summary>
    public long Peak { get; private set; }

    /// <summary>The sandbox of the copy: <c>bwrap</c> when every program that ran was in it; <c>none</c> otherwise, and when none ran.</summary>
    public string Sandbox => m_ran && !m_outside ? ProofResultWords.BWRAP : ProofResultWords.NONE;

    #endregion
}
