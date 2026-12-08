using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// What a <c>check</c> row's settled state must come to, written as data from the documents'
/// contract and not from the settlement's code: the first rule of <see cref="RULES"/> that matches
/// decides the row's status, its verdict and which answer it rests on; the words that follow from
/// those (confirmation, counted, assurance, agreement with the label, heartbeats, flip, alarms) have
/// their own tables.
/// </summary>
internal static class ProofRowExpectations
{
    #region Constants

    /// <summary>
    /// The rows, first rule to last. <c>Answer</c> names the answer the row is written from
    /// (<c>first</c>, <c>recheck</c>, <c>dispute</c>; <c>=dispute</c>: the first one when it is the dispute round's);
    /// <c>Recheck</c> the re-check's result (<c>=dispute</c>: agree when neither the re-check nor the dispute round
    /// says otherwise than the first answer; <c>=answered</c>: agree when there was a re-check and either round
    /// brought an answer); <c>Copies</c> the rounds whose answers the row rests on.
    /// </summary>
    private static readonly Rule[] RULES =
    [
        new("refused by the set", When: state => state.Status == "refused", Status: "refused", Assurance: "complete"),
        new("no node answered", When: state => state.Status != "ok" || state.First is null, Status: "no_result", Assurance: "partial"),
        new("two of three machines settled it", When: state => state.Dispute?.Dispute == "resolved", Answer: "=dispute", SettledBy: "dispute", Recheck: "=dispute", Copies: "dispute"),
        new("the re-check's two machines agreed", When: state => state.Dispute is null && Of(state.Recheck) == (state.First!.Verdict, 2), Answer: "first", SettledBy: "copies",
            Recheck: "agree", Copies: "first+recheck"),
        new("the re-check's two machines settled another verdict", When: state => state.Dispute is null && state.First!.Verdict != "accepted" && Of(state.Recheck) is (not ("" or "accepted"), 2), Answer: "recheck",
            SettledBy: "copies", Recheck: "disagree", Copies: "recheck"),
        new("an answer contradicts another", When: state => state.First!.Verdict == "" || Other(state.First, state.Recheck) || Other(state.First, state.Dispute), Status: "disputed",
            Assurance: "disputed", SettledBy: "dispute", Recheck: "disputed"),
        new("the repair round's two machines agreed", When: state => state.Dispute is null && state.Recheck is null && state.First!.Machines == 2, Answer: "first", SettledBy: "copies",
            Copies: "first"),
        new("nothing contradicts the one answer", When: _ => true, Answer: "first", SettledBy: "one_copy", Recheck: "=answered", Copies: "first+recheck+dispute")
    ];

    /// <summary>The verdicts a label is held to: the settled mathematical ones.</summary>
    private static readonly string[] MATHEMATICAL = ["accepted", "rejected", "incomplete", "axioms_refused", "statement_mismatch"];

    #endregion

    #region Functions

    /// <summary>What a row's state must come to.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The expected settlement, and the name of the rule that decided it.</returns>
    public static (ProofRowSettlementData Expected, string Rule) Of(ProofRowStateData state)
    {
        var rule = RULES.First(rule => rule.When(state));
        if (rule.Answer.Length == 0)
            return (Unanswered(state, rule), rule.Name);

        var first = state.First!;
        var source = rule.Answer != "=dispute" ? rule.Answer : state.Dispute!.Verdict == first.Verdict ? "first" : "dispute";
        var answer = source switch { "first" => first, "recheck" => state.Recheck!, _ => state.Dispute! };
        var verdict = answer.Verdict;
        var accepted = verdict == "accepted";
        var confirmation = accepted ? state.Confirmation ?? new ProofRowConfirmationData { Result = "unavailable" } : null;
        var bound = state.Binding == "bound";
        var recheck = state.Recheck is null ? null : rule.Recheck switch
        {
            "=dispute" => verdict == first.Verdict && !(state.Recheck.Verdict != "" && state.Recheck.Verdict != first.Verdict) ? "agree" : "disagree",
            "=answered" => state.Recheck.Copies + (state.Dispute?.Copies ?? 0) > 0 ? "agree" : null,
            _ => rule.Recheck
        };

        var expected = new ProofRowSettlementData
        {
            Status = "ok",
            Code = "",
            Verdict = verdict,
            Execution = answer.Execution,
            Path = answer.Path,
            ConfirmationResult = confirmation?.Result ?? "none",
            ConfirmationScope = "artifact",
            ConfirmationCode = confirmation?.Result == "refused" ? confirmation.Code : "",
            ConfirmationCopies = confirmation?.Copies ?? 0,
            ConfirmationMachines = confirmation?.Machines ?? 0,
            ConfirmationSettledBy = confirmation?.SettledBy ?? "",
            Counted = !accepted ? "none" : confirmation!.Result == "confirmed" ? "verified" : "unverified",
            RecheckResult = recheck,
            RecheckVerdict = recheck is null ? null : verdict,
            Copies = rule.Copies.Split('+').Sum(round => round switch { "first" => first.Copies, "recheck" => state.Recheck?.Copies ?? 0, _ => state.Dispute?.Copies ?? 0 }),
            SettledBy = rule.SettledBy,
            Assurance = accepted
                ? confirmation!.Result == "disputed" ? "disputed" : confirmation.Result == "confirmed" && confirmation.SettledBy is "copies" or "dispute" && bound ? "complete" : "partial"
                : rule.SettledBy != "one_copy" && bound ? "complete" : "partial",
            ExpectedAgreement = state.Expected is "accepted" or "not_accepted" && MATHEMATICAL.Contains(verdict)
                ? (verdict == "accepted") == (state.Expected == "accepted") ? "agree" : "disagree"
                : "n/a",
            HeartbeatsKept = answer.Execution == "completed",
            Flip = state.Flip,
            Alarms = accepted && confirmation!.Result == "refused" ? ["accepted_confirmation_refused"] : [],
            Answer = source
        };

        return (expected, rule.Name);
    }

    #endregion

    #region Tools

    private static (string Verdict, int Machines) Of(ProofRowAnswerData? answer)
    {
        return (answer?.Verdict ?? "", answer?.Machines ?? 0);
    }

    /// <summary>Whether a round brought answers that say something else than the first one.</summary>
    private static bool Other(ProofRowAnswerData first, ProofRowAnswerData? round)
    {
        return round is { Copies: > 0 } && round.Verdict != first.Verdict;
    }

    private static ProofRowSettlementData Unanswered(ProofRowStateData state, Rule rule)
    {
        var disputed = rule.Status == "disputed";
        return new ProofRowSettlementData
        {
            Status = rule.Status,
            Code = disputed ? state.Dispute?.Dispute is { Length: > 0 } outcome ? outcome : "too_few_copies" : state.Code,
            Verdict = "none",
            Execution = "none",
            Path = "none",
            ConfirmationResult = "none",
            ConfirmationScope = "artifact",
            ConfirmationCode = "",
            Counted = "none",
            RecheckResult = disputed && state.Recheck is not null ? "disputed" : null,
            RecheckVerdict = disputed && state.Recheck is not null ? "none" : null,
            SettledBy = rule.SettledBy,
            Assurance = rule.Assurance,
            ExpectedAgreement = "n/a"
        };
    }

    #endregion

    #region Types

    /// <summary>One rule of a row.</summary>
    private sealed record Rule(
        string Name,
        Func<ProofRowStateData, bool> When,
        string Status = "ok",
        string Assurance = "",
        string Answer = "",
        string SettledBy = "",
        string Recheck = "",
        string Copies = "");

    #endregion
}
