using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The rulings of a step's packages as the ledger stands: of its first round alone while that is all that is in (what
/// the round sent again is planned from), and of both rounds once the second is taken in. One reading of the ledger,
/// which the plans and the certificate share, so nothing is sent again for a reason the documents do not know.
/// </summary>
internal static class ProofReplayRulings
{
    #region Functions

    /// <summary>
    /// The rulings of a step's packages of one verification.
    /// </summary>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="step">The step.</param>
    /// <param name="verification">The verification: one of the step's, or <c>statement_check</c> of the compiled form's export.</param>
    /// <returns>Each package of the first round with its ruling, in the plan's order; none when the first round is not in.</returns>
    public static List<ProofReplayEntry> Of(ProofReplayLedger ledger, ProofReplayStep step, string verification)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(step);

        var first = ledger.Round(step, again: false);
        if (first is not { Taken: true })
            return [];

        var again = ledger.Round(step, again: true);
        var asked = verification == ProofRunWords.STATEMENT_CHECK ? ProofResultWords.EXPORT_COMPILED : verification;
        var entries = new List<ProofReplayEntry>();
        foreach (var record in first.Packages.Where(package => package.Verification == asked))
        {
            var views = Views(first, record.Ticket, verification);
            if (again is not { Taken: true })
            {
                entries.Add(new ProofReplayEntry(record, ProofReplayRuling.First(views, first.Copies), verification));
                continue;
            }

            var repeated = again.Packages.Find(package => package.Key == record.Key);
            var againViews = repeated is null ? null : Views(again, repeated.Ticket, verification);
            entries.Add(new ProofReplayEntry(record, ProofReplayRuling.Of(views, first.Copies, againViews, again.Copies), verification));
        }

        return entries;
    }

    #endregion

    #region Tools

    private static List<ProofReplayView> Views(ProofReplayRoundData round, string ticket, string verification)
    {
        return [.. round.Answers.Where(answer => answer.Ticket == ticket).Select(answer => ProofReplayKeys.View(answer, verification))];
    }

    #endregion
}
