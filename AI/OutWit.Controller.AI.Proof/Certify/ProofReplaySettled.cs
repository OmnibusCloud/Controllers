using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// What the steps a later step needs settled to, as the ledger stands: the challenge's export two machines agreed on, the
/// compiled form's export and its statement check. A step whose answer did not settle, or settled a refusal, gives
/// nothing: what needs it is not sent.
/// </summary>
internal static class ProofReplaySettled
{
    #region Functions

    /// <summary>The settled export of the challenge; null when it did not settle an export.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <returns>The copy whose answer stands.</returns>
    public static ProofChallengeExportData? Challenge(ProofReplayLedger ledger)
    {
        var settled = Settled(ledger, ProofReplayStep.CHALLENGE, ProofResultWords.CHALLENGE_EXPORT)?.Copy.Challenge;
        return settled is { Refusal.Length: 0, Export: not null } ? settled : null;
    }

    /// <summary>The settled export made from the compiled files; null when it did not settle one the pre-check accepted.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <returns>The copy whose answer stands.</returns>
    public static ProofCompiledExportData? Export(ProofReplayLedger ledger)
    {
        var settled = Settled(ledger, ProofReplayStep.EXPORT, ProofResultWords.EXPORT_COMPILED)?.Copy.Export;
        return settled is { Refusal.Length: 0, Export: not null, Precheck.IsAccepted: true } ? settled : null;
    }

    /// <summary>The statement check's settled answer: <c>passed</c>, a refusal, or null when it did not settle.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <returns>The outcome.</returns>
    public static string? Check(ProofReplayLedger ledger)
    {
        return Settled(ledger, ProofReplayStep.EXPORT, ProofRunWords.STATEMENT_CHECK)?.Copy.Export?.CheckOutcome;
    }

    /// <summary>Whether the statement check settled a refusal, which ends the compiled form's run before either stage.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <returns>True for a settled refusal.</returns>
    public static bool CheckRefused(ProofReplayLedger ledger)
    {
        return Check(ledger) is ProofResultWords.STATEMENT_MISMATCH or ProofResultWords.AXIOMS_REFUSED;
    }

    /// <summary>The answer that stands for the only package of a step's verification; null when none does.</summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="step">The step.</param>
    /// <param name="verification">The verification.</param>
    /// <returns>The answer.</returns>
    public static ProofReplayView? Settled(ProofReplayLedger ledger, ProofReplayStep step, string verification)
    {
        var entries = ProofReplayRulings.Of(ledger, step, verification);
        return entries.Count == 1 ? entries[0].Ruling.Settled : null;
    }

    #endregion
}
