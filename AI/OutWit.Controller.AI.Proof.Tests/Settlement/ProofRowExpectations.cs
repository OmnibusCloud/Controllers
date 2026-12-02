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
    /// The rows, first rule to last. <c>Answer</c> names the answer the verdict comes from
    /// (<c>first</c>, <c>recheck</c>, <c>dispute</c>); <c>Process</c> the one whose process ended as
    /// the row says; <c>Recheck</c> the re-check's result (<c>=dispute</c>: agree when the dispute
    /// round gave the first verdict).
    /// </summary>
    private static readonly Rule[] RULES =
    [
        new("refused by the set", When: state => state.Status == "refused", Status: "refused", Assurance: "complete"),
        new("no node answered", When: state => state.Status != "ok" || state.First is null, Status: "no_result", Assurance: "partial"),
        new("not re-checked", When: state => state.Recheck is null, Answer: "first", Process: "first", SettledBy: "one_copy", Copies: "first"),
        new("the re-check agreed", When: state => state.Recheck!.Verdict == state.First!.Verdict, Answer: "first", Process: "first", SettledBy: "copies", Recheck: "agree",
            Copies: "first+recheck"),
        new("the re-check settled another verdict", When: state => state.Recheck!.Verdict is not ("" or "accepted"), Answer: "recheck", Process: "recheck", SettledBy: "copies",
            Recheck: "disagree", Copies: "recheck"),
        new("the dispute stands", When: state => state.Dispute is null || state.Dispute.Dispute != "resolved", Status: "disputed", Assurance: "disputed", SettledBy: "dispute",
            Recheck: "disputed"),
        new("the dispute round settled", When: _ => true, Answer: "dispute", Process: "dispute-or-first", SettledBy: "dispute", Recheck: "=dispute", Copies: "dispute")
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

        var answer = rule.Answer switch { "first" => state.First!, "recheck" => state.Recheck!, _ => state.Dispute! };
        var verdict = answer.Verdict;
        var process = rule.Process == "dispute-or-first" && verdict == state.First!.Verdict ? state.First! : answer;
        var accepted = verdict == "accepted";
        var confirmation = accepted ? state.Confirmation ?? new ProofRowConfirmationData { Result = "unavailable" } : null;
        var bound = state.Binding == "bound";
        var other = state.Recheck is null ? null : state.Recheck.Verdict.Length > 0 ? state.Recheck.Verdict : verdict;

        var expected = new ProofRowSettlementData
        {
            Status = "ok",
            Code = "",
            Verdict = verdict,
            Execution = process.Execution,
            Path = process.Path,
            ConfirmationResult = confirmation?.Result ?? "none",
            ConfirmationScope = "artifact",
            ConfirmationCode = confirmation?.Result == "refused" ? confirmation.Code : "",
            ConfirmationCopies = confirmation?.Copies ?? 0,
            ConfirmationMachines = confirmation?.Machines ?? 0,
            ConfirmationSettledBy = confirmation?.SettledBy ?? "",
            Counted = !accepted ? "none" : confirmation!.Result == "confirmed" ? "verified" : "unverified",
            RecheckResult = rule.Recheck == "=dispute" ? state.Recheck!.Verdict == "" && verdict == state.First!.Verdict ? "agree" : "disagree" : rule.Recheck.Length == 0 ? null : rule.Recheck,
            RecheckVerdict = state.Recheck is null ? null : verdict,
            Copies = rule.Copies switch { "first" => state.First!.Copies, "first+recheck" => state.First!.Copies + state.Recheck!.Copies, "recheck" => state.Recheck!.Copies, _ => state.Dispute!.Copies },
            SettledBy = rule.SettledBy,
            Assurance = accepted
                ? confirmation!.Result == "disputed" ? "disputed" : confirmation.Result == "confirmed" && confirmation.SettledBy is "copies" or "dispute" && bound ? "complete" : "partial"
                : state.Recheck is not null && bound ? "complete" : "partial",
            ExpectedAgreement = state.Expected is "accepted" or "not_accepted" && MATHEMATICAL.Contains(verdict)
                ? (verdict == "accepted") == (state.Expected == "accepted") ? "agree" : "disagree"
                : "n/a",
            HeartbeatsKept = process.Execution == "completed",
            Flip = other is not null && other != state.First!.Verdict && (other == "budget" || state.First!.Verdict == "budget"),
            Alarms = accepted && confirmation!.Result == "refused" ? ["accepted_confirmation_refused"] : []
        };

        return (expected, rule.Name);
    }

    #endregion

    #region Tools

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
            RecheckResult = disputed ? "disputed" : null,
            RecheckVerdict = disputed ? "none" : null,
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
        string Process = "",
        string SettledBy = "",
        string Recheck = "",
        string Copies = "");

    #endregion
}
