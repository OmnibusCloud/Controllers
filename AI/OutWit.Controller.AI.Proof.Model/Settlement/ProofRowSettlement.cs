namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// The settlement of a <c>check</c> row: one pure function from the row's settled state (the set's
/// refusal or the nodes' silence, the first answer, the sampled re-check, the dispute round, the
/// confirmation, the label, the binding) to the words the results write for it.
/// <list type="bullet">
/// <item>A row no node answered (<c>refused</c>, <c>no_result</c>) has no verdict, no execution
/// and no path. A refused row's assurance is <c>complete</c>: the refusal policy ran in full, not
/// that a proof was verified; a row without a result is <c>partial</c>.</item>
/// <item>A re-check's two copies settle a non-accepted row: their verdict is the row's, the first
/// answer's or another. An acceptance they find against the first answer, and copies that do not
/// agree, go to the dispute round, whose package carries the confirmation of an accepted export; a
/// dispute that stands makes the row <c>disputed</c>.</item>
/// <item>The verdict stays the elaborator's; <c>counted</c> is what a metric reads:
/// <c>verified</c> only for an accepted row whose confirmation is <c>confirmed</c>.</item>
/// <item>Two answers on either side of the budget are a flip: the re-check settles the row, which
/// says so, and the flip is reported apart, never counted as a disagreement.</item>
/// </list>
/// </summary>
public static class ProofRowSettlement
{
    #region Functions

    /// <summary>Settles a row.</summary>
    /// <param name="state">The row's settled state.</param>
    /// <returns>What the state comes to.</returns>
    /// <exception cref="ArgumentNullException">There is no state.</exception>
    public static ProofRowSettlementData Settle(ProofRowStateData state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var first = state.First;
        if (state.Status != ProofRunWords.OK || first is null)
            return Unanswered(state);

        var recheck = state.Recheck;
        if (recheck is null)
            return Answered(state, first, first, ProofRunWords.ONE_COPY, first.Copies, null, null, false);

        var split = string.IsNullOrEmpty(recheck.Verdict);
        var acceptance = recheck.Verdict == ProofResultWords.ACCEPTED && first.Verdict != ProofResultWords.ACCEPTED;
        if (!split && !acceptance)
        {
            var agree = recheck.Verdict == first.Verdict;
            return Answered(state, recheck, agree ? first : recheck, ProofRunWords.COPIES, recheck.Copies + (agree ? first.Copies : 0),
                agree ? ProofRunWords.AGREE : ProofRunWords.DISAGREE, recheck.Verdict, IsFlip(first.Verdict, recheck.Verdict));
        }

        var dispute = state.Dispute;
        if (dispute is null || dispute.Dispute != ProofRunWords.RESOLVED)
            return Disputed(dispute?.Dispute is { Length: > 0 } outcome ? outcome : ProofRunWords.TOO_FEW_COPIES);

        // The dispute round settles it: copies of the re-check that split agree with the first
        // answer when the round gives the first verdict; an acceptance found against the first
        // answer is a disagreement whatever the round gives.
        var result = split && dispute.Verdict == first.Verdict ? ProofRunWords.AGREE : ProofRunWords.DISAGREE;
        var flip = IsFlip(first.Verdict, split ? dispute.Verdict : recheck.Verdict);
        return Answered(state, dispute, dispute.Verdict == first.Verdict ? first : dispute, ProofRunWords.DISPUTE, dispute.Copies, result, dispute.Verdict, flip);
    }

    #endregion

    #region Tools

    private static ProofRowSettlementData Answered(ProofRowStateData state, ProofRowAnswerData settled, ProofRowAnswerData process, string settledBy, int copies,
        string? recheckResult, string? recheckVerdict, bool flip)
    {
        var verdict = settled.Verdict;
        var accepted = verdict == ProofResultWords.ACCEPTED;
        var confirmation = accepted ? state.Confirmation ?? new ProofRowConfirmationData { Result = ProofRunWords.UNAVAILABLE } : null;
        var confirmed = confirmation?.Result == ProofRunWords.CONFIRMED;

        return new ProofRowSettlementData
        {
            Status = ProofRunWords.OK,
            Code = "",
            Verdict = verdict,
            Execution = process.Execution,
            Path = process.Path,
            ConfirmationResult = confirmation?.Result ?? ProofRunWords.NONE,
            ConfirmationScope = ProofRunWords.ARTIFACT,
            ConfirmationCode = confirmation?.Result == ProofRunWords.REFUSED ? confirmation.Code : "",
            ConfirmationCopies = confirmation?.Copies ?? 0,
            ConfirmationMachines = confirmation?.Machines ?? 0,
            ConfirmationSettledBy = confirmation?.SettledBy ?? "",
            Counted = accepted ? confirmed ? ProofRunWords.VERIFIED : ProofRunWords.UNVERIFIED : ProofRunWords.NONE,
            RecheckResult = recheckResult,
            RecheckVerdict = recheckVerdict,
            Copies = copies,
            SettledBy = settledBy,
            Assurance = Assurance(state, accepted, confirmation, settledBy),
            ExpectedAgreement = ExpectedAgreement(state.Expected, verdict),
            HeartbeatsKept = process.Execution == ProofResultWords.COMPLETED,
            Flip = flip,
            Alarms = accepted && confirmation?.Result == ProofRunWords.REFUSED ? [ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED] : []
        };
    }

    private static string Assurance(ProofRowStateData state, bool accepted, ProofRowConfirmationData? confirmation, string settledBy)
    {
        var bound = state.Binding == ProofRunWords.BOUND;
        if (accepted)
        {
            if (confirmation!.Result == ProofRunWords.DISPUTED)
                return ProofRunWords.DISPUTED;

            var twoCopies = confirmation.SettledBy is ProofRunWords.COPIES or ProofRunWords.DISPUTE;
            return confirmation.Result == ProofRunWords.CONFIRMED && twoCopies && bound ? ProofRunWords.COMPLETE : ProofRunWords.PARTIAL;
        }

        // A non-accepted verdict is complete when two machines agreed on its re-check.
        var rechecked = state.Recheck is not null && settledBy is ProofRunWords.COPIES or ProofRunWords.DISPUTE;
        return rechecked && bound ? ProofRunWords.COMPLETE : ProofRunWords.PARTIAL;
    }

    private static string ExpectedAgreement(string expected, string verdict)
    {
        if (expected is not (ProofResultWords.ACCEPTED or ProofRunWords.NOT_ACCEPTED))
            return ProofRunWords.NOT_APPLICABLE;

        // Only a settled mathematical verdict is held to a label: a missing answer, the budget and a
        // challenge that does not elaborate are no evidence either way.
        if (verdict is not (ProofResultWords.ACCEPTED or ProofResultWords.REJECTED or ProofResultWords.INCOMPLETE or ProofResultWords.AXIOMS_REFUSED or ProofResultWords.STATEMENT_MISMATCH))
            return ProofRunWords.NOT_APPLICABLE;

        return (verdict == ProofResultWords.ACCEPTED) == (expected == ProofResultWords.ACCEPTED) ? ProofRunWords.AGREE : ProofRunWords.DISAGREE;
    }

    private static bool IsFlip(string first, string other)
    {
        return first != other && (first == ProofResultWords.BUDGET || other == ProofResultWords.BUDGET);
    }

    private static ProofRowSettlementData Unanswered(ProofRowStateData state)
    {
        var refused = state.Status == ProofRunWords.REFUSED;
        var row = Empty(refused ? ProofRunWords.REFUSED : ProofRunWords.NO_RESULT, refused || state.Status == ProofRunWords.NO_RESULT ? state.Code : ProofRunRefusals.NO_ANSWER);
        row.SettledBy = "";
        row.Assurance = refused ? ProofRunWords.COMPLETE : ProofRunWords.PARTIAL;
        return row;
    }

    private static ProofRowSettlementData Disputed(string outcome)
    {
        var row = Empty(ProofRunWords.DISPUTED, outcome);
        row.RecheckResult = ProofRunWords.DISPUTED;
        row.RecheckVerdict = ProofResultWords.NONE;
        row.SettledBy = ProofRunWords.DISPUTE;
        row.Assurance = ProofRunWords.DISPUTED;
        return row;
    }

    private static ProofRowSettlementData Empty(string status, string code)
    {
        return new ProofRowSettlementData
        {
            Status = status,
            Code = code,
            Verdict = ProofResultWords.NONE,
            Execution = ProofResultWords.NONE,
            Path = ProofResultWords.NONE,
            ConfirmationResult = ProofRunWords.NONE,
            ConfirmationScope = ProofRunWords.ARTIFACT,
            ConfirmationCode = "",
            Counted = ProofRunWords.NONE,
            ExpectedAgreement = ProofRunWords.NOT_APPLICABLE
        };
    }

    #endregion
}
