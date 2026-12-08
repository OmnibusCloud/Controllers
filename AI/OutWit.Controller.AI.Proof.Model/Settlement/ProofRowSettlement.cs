namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// The settlement of a <c>check</c> row: one pure function from the row's settled state (the set's
/// refusal or the nodes' silence, the first answer, the sampled re-check, the dispute round, the
/// confirmation, the label, the binding) to the words the results write for it. Answers are compared by
/// their key (<see cref="ProofAnswerKey"/>) and by nothing else.
/// <list type="bullet">
/// <item>A row no node answered (<c>refused</c>, <c>no_result</c>) has no verdict, no execution
/// and no path. A refused row's assurance is <c>complete</c>: the refusal policy ran in full, not
/// that a proof was verified; a row without a result is <c>partial</c>.</item>
/// <item>Two equal answers of two machines in one round settle a row (<c>copies</c>): the two that were asked
/// when the first gave no answer, and the two of a re-check, whose answer is the row's, the first one or another.
/// An answer of one machine is the row's as long as no other contradicts it (<c>one_copy</c>), and so are equal
/// answers the platform did not say the packages of: they may all be one machine's.</item>
/// <item>What two machines did not settle, an acceptance a re-check finds against the first answer, and a first
/// acceptance a re-check does not repeat go to the dispute round: two equal answers of its three settle the row (<c>dispute</c>). When they do not, the row
/// keeps its answer if nothing any machine said contradicts it, and is <c>disputed</c> if something does.</item>
/// <item>The verdict stays the elaborator's; <c>counted</c> is what a metric reads:
/// <c>verified</c> only for an accepted row whose confirmation is <c>confirmed</c>.</item>
/// <item>Two answers on either side of the budget are a flip: the row says so, and the flip is reported apart,
/// never counted as a lie.</item>
/// </list>
/// </summary>
public static class ProofRowSettlement
{
    #region Constants

    /// <summary>The row is written from its first answer.</summary>
    public const string FIRST = "first";

    /// <summary>The row is written from its re-check's answer.</summary>
    public const string RECHECK = "recheck";

    /// <summary>The row is written from the dispute round's answer.</summary>
    public const string DISPUTE = "dispute";

    /// <summary>The machines that must give one answer in one round for it to rest on more than one machine's word.</summary>
    public const int MACHINES = 2;

    #endregion

    #region Functions

    /// <summary>Settles a row.</summary>
    /// <param name="state">The row's settled state.</param>
    /// <returns>What the state comes to.</returns>
    /// <exception cref="ArgumentNullException">There is no state.</exception>
    public static ProofRowSettlementData Settle(ProofRowStateData state)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (state.Status != ProofRunWords.OK || state.First is null)
            return Unanswered(state);

        if (state.Dispute?.Dispute == ProofRunWords.RESOLVED)
            return ByThree(state, state.First, state.Dispute);

        return state.Dispute is null && ByRecheck(state, state.First) is { } settled ? settled : ByOne(state, state.First);
    }

    #endregion

    #region Tools

    /// <summary>The dispute round settled it. The re-check agreed with the first answer when neither it nor the round said otherwise.</summary>
    private static ProofRowSettlementData ByThree(ProofRowStateData state, ProofRowAnswerData first, ProofRowAnswerData dispute)
    {
        var settled = ProofAnswerKey.Of(dispute);
        var asFirst = settled == ProofAnswerKey.Of(first);
        var recheck = state.Recheck;
        var otherwise = recheck is { Verdict.Length: > 0 } && ProofAnswerKey.Of(recheck) != ProofAnswerKey.Of(first);
        return Answered(state, asFirst ? first : dispute, asFirst ? FIRST : DISPUTE, ProofRunWords.DISPUTE, dispute.Copies,
            recheck is null ? null : asFirst && !otherwise ? ProofRunWords.AGREE : ProofRunWords.DISAGREE);
    }

    /// <summary>
    /// The two machines of the re-check settled it, for the first answer, for one that does not contradict it (an
    /// acceptance whose export one side could not make: the row takes the answer that has the export), or for another.
    /// Where an acceptance is on either side and they do not repeat it, it is not theirs to settle: three more machines
    /// are asked.
    /// </summary>
    private static ProofRowSettlementData? ByRecheck(ProofRowStateData state, ProofRowAnswerData first)
    {
        if (state.Recheck is not { Verdict.Length: > 0, Machines: >= MACHINES } recheck)
            return null;

        var settled = ProofAnswerKey.Of(first);
        var again = ProofAnswerKey.Of(recheck);
        if (again == settled || !again.Contradicts(settled))
        {
            var (answer, word) = settled.ExportSha256.Length == 0 && again.ExportSha256.Length > 0 ? (recheck, RECHECK) : (first, FIRST);
            return Answered(state, answer, word, ProofRunWords.COPIES, first.Copies + recheck.Copies, ProofRunWords.AGREE);
        }

        return recheck.Verdict == ProofResultWords.ACCEPTED || first.Verdict == ProofResultWords.ACCEPTED
            ? null
            : Answered(state, recheck, RECHECK, ProofRunWords.COPIES, recheck.Copies, ProofRunWords.DISAGREE);
    }

    /// <summary>
    /// No round's machines settled it but the first's, when those were two: the row keeps its answer when no other
    /// contradicts it.
    /// </summary>
    private static ProofRowSettlementData ByOne(ProofRowStateData state, ProofRowAnswerData first)
    {
        var settled = ProofAnswerKey.Of(first);
        var others = new[] { (Answer: state.Recheck, Word: RECHECK), (Answer: state.Dispute, Word: DISPUTE) }.Where(other => other.Answer is { Copies: > 0 }).ToList();
        if (first.Verdict.Length == 0 || others.Exists(other => other.Answer!.Verdict.Length == 0 || ProofAnswerKey.Of(other.Answer).Contradicts(settled)))
            return Disputed(state);

        // An export one machine made and another could not: the row has it.
        var (answer, word) = settled is { Verdict: ProofResultWords.ACCEPTED, ExportSha256: "" } && others.Find(other => other.Answer!.ExportSha256.Length > 0) is { Answer: { } exported } found
            ? (exported, found.Word)
            : (first, FIRST);
        return Answered(state, answer, word, first.Machines >= MACHINES && state.Dispute is null ? ProofRunWords.COPIES : ProofRunWords.ONE_COPY,
            first.Copies + others.Sum(other => other.Answer!.Copies), state.Recheck is null || others.Count == 0 ? null : ProofRunWords.AGREE);
    }

    private static ProofRowSettlementData Answered(ProofRowStateData state, ProofRowAnswerData answer, string word, string settledBy, int copies, string? recheck)
    {
        var accepted = answer.Verdict == ProofResultWords.ACCEPTED;
        var confirmation = accepted ? state.Confirmation ?? new ProofRowConfirmationData { Result = ProofRunWords.UNAVAILABLE } : null;
        var confirmed = confirmation?.Result == ProofRunWords.CONFIRMED;

        return new ProofRowSettlementData
        {
            Status = ProofRunWords.OK,
            Code = "",
            Verdict = answer.Verdict,
            Execution = answer.Execution,
            Path = answer.Path,
            ConfirmationResult = confirmation?.Result ?? ProofRunWords.NONE,
            ConfirmationScope = ProofRunWords.ARTIFACT,
            ConfirmationCode = confirmation?.Result == ProofRunWords.REFUSED ? confirmation.Code : "",
            ConfirmationCopies = confirmation?.Copies ?? 0,
            ConfirmationMachines = confirmation?.Machines ?? 0,
            ConfirmationSettledBy = confirmation?.SettledBy ?? "",
            Counted = accepted ? confirmed ? ProofRunWords.VERIFIED : ProofRunWords.UNVERIFIED : ProofRunWords.NONE,
            RecheckResult = recheck,
            RecheckVerdict = recheck is null ? null : answer.Verdict,
            Copies = copies,
            SettledBy = settledBy,
            Assurance = Assurance(state, accepted, confirmation, settledBy),
            ExpectedAgreement = ExpectedAgreement(state.Expected, answer.Verdict),
            HeartbeatsKept = answer.Execution == ProofResultWords.COMPLETED,
            Flip = state.Flip,
            Alarms = accepted && confirmation?.Result == ProofRunWords.REFUSED ? [ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED] : [],
            Answer = word
        };
    }

    private static string Assurance(ProofRowStateData state, bool accepted, ProofRowConfirmationData? confirmation, string settledBy)
    {
        // An accepted item is complete when two machines confirmed its export, another when two machines gave its verdict.
        if (accepted && confirmation!.Result == ProofRunWords.DISPUTED)
            return ProofRunWords.DISPUTED;

        var byTwo = (accepted ? confirmation!.SettledBy : settledBy) is ProofRunWords.COPIES or ProofRunWords.DISPUTE;
        var settled = !accepted || confirmation!.Result == ProofRunWords.CONFIRMED;
        return byTwo && settled && state.Binding == ProofRunWords.BOUND ? ProofRunWords.COMPLETE : ProofRunWords.PARTIAL;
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

    private static ProofRowSettlementData Unanswered(ProofRowStateData state)
    {
        var refused = state.Status == ProofRunWords.REFUSED;
        var row = Empty(refused ? ProofRunWords.REFUSED : ProofRunWords.NO_RESULT, refused || state.Status == ProofRunWords.NO_RESULT ? state.Code : ProofRunRefusals.NO_ANSWER);
        row.SettledBy = "";
        row.Assurance = refused ? ProofRunWords.COMPLETE : ProofRunWords.PARTIAL;
        return row;
    }

    private static ProofRowSettlementData Disputed(ProofRowStateData state)
    {
        var row = Empty(ProofRunWords.DISPUTED, state.Dispute?.Dispute is { Length: > 0 } outcome ? outcome : ProofRunWords.TOO_FEW_COPIES);
        row.RecheckResult = state.Recheck is null ? null : ProofRunWords.DISPUTED;
        row.RecheckVerdict = state.Recheck is null ? null : ProofResultWords.NONE;
        row.SettledBy = ProofRunWords.DISPUTE;
        row.Assurance = ProofRunWords.DISPUTED;
        row.Flip = state.Flip;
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
