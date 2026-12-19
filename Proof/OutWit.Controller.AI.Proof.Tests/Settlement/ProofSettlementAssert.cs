using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Tests.Settlement;

/// <summary>
/// Compares settlements member by member and names a state in one line, so that a test over a
/// million combinations says which member of which combination differs.
/// </summary>
internal static class ProofSettlementAssert
{
    #region Functions

    /// <summary>The members of a certificate's settlement that differ from the expected one.</summary>
    /// <param name="actual">The settlement.</param>
    /// <param name="expected">What it must be.</param>
    /// <returns>One line a member that differs.</returns>
    public static List<string> Differences(ProofCertificateSettlementData actual, ProofCertificateSettlementData expected)
    {
        var differences = new List<string>();
        Check(differences, "outcome", actual.Outcome, expected.Outcome);
        Check(differences, "execution", actual.Execution, expected.Execution);
        Check(differences, "assurance", actual.Assurance, expected.Assurance);
        Check(differences, "reasons", string.Join(",", actual.AssuranceReasons), string.Join(",", expected.AssuranceReasons));
        Check(differences, "refusal", $"{actual.RefusalCode}@{actual.RefusalWhere}", $"{expected.RefusalCode}@{expected.RefusalWhere}");
        Check(differences, "alarms", string.Join(",", actual.Alarms), string.Join(",", expected.Alarms));
        Check(differences, "full", $"{actual.FullState}:{actual.FullOutcome}", $"{expected.FullState}:{expected.FullOutcome}");
        Check(differences, "fast", $"{actual.FastState}:{actual.FastOutcome}", $"{expected.FastState}:{expected.FastOutcome}");
        Check(differences, "statement_integrity", $"{actual.StatementIntegrity}/{actual.CheckedBy}", $"{expected.StatementIntegrity}/{expected.CheckedBy}");
        Check(differences, "axiom_integrity", actual.AxiomIntegrity, expected.AxiomIntegrity);
        Check(differences, "kernel_verification", $"{actual.KernelVerification}/{actual.KernelScope}", $"{expected.KernelVerification}/{expected.KernelScope}");
        Check(differences, "execution_integrity", actual.ExecutionIntegrity, expected.ExecutionIntegrity);
        Check(differences, "binding", actual.Binding, expected.Binding);
        Check(differences, "disputes", actual.Disputes.ToString(), expected.Disputes.ToString());
        return differences;
    }

    /// <summary>The members of a row's settlement that differ from the expected one.</summary>
    /// <param name="actual">The settlement.</param>
    /// <param name="expected">What it must be.</param>
    /// <returns>One line a member that differs.</returns>
    public static List<string> Differences(ProofRowSettlementData actual, ProofRowSettlementData expected)
    {
        var differences = new List<string>();
        Check(differences, "status", $"{actual.Status}:{actual.Code}", $"{expected.Status}:{expected.Code}");
        Check(differences, "verdict", actual.Verdict, expected.Verdict);
        Check(differences, "execution", $"{actual.Execution}/{actual.Path}", $"{expected.Execution}/{expected.Path}");
        Check(differences, "confirmation", Confirmation(actual), Confirmation(expected));
        Check(differences, "counted", actual.Counted, expected.Counted);
        Check(differences, "recheck", $"{actual.RecheckResult ?? "null"}:{actual.RecheckVerdict ?? "null"}", $"{expected.RecheckResult ?? "null"}:{expected.RecheckVerdict ?? "null"}");
        Check(differences, "copies", $"{actual.Copies}/{actual.SettledBy}", $"{expected.Copies}/{expected.SettledBy}");
        Check(differences, "assurance", actual.Assurance, expected.Assurance);
        Check(differences, "expected_agreement", actual.ExpectedAgreement, expected.ExpectedAgreement);
        Check(differences, "answer", actual.Answer, expected.Answer);
        Check(differences, "heartbeats", actual.HeartbeatsKept.ToString(), expected.HeartbeatsKept.ToString());
        Check(differences, "flip", actual.Flip.ToString(), expected.Flip.ToString());
        Check(differences, "alarms", string.Join(",", actual.Alarms), string.Join(",", expected.Alarms));
        return differences;
    }

    /// <summary>A certificate's state in one line: the shape, the binding and each step's class.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The line.</returns>
    public static string Describe(ProofCertificateStateData state)
    {
        var steps = new[] { state.Profile, state.ChallengeExport, state.ExportCompiled, state.Fast, state.Caps, state.Precheck, state.Compare, state.Kernel }
            .OfType<ProofStepData>()
            .Select(step => $"{step.Step}={Step(step)}");

        return $"{state.Form}/{state.Stages} {state.Binding}{(state.ProfilePinned ? " pinned" : "")} {string.Join(" ", steps)}";
    }

    /// <summary>A row's state in one line.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The line.</returns>
    public static string Describe(ProofRowStateData state)
    {
        static string Answer(ProofRowAnswerData? answer)
        {
            return answer is null ? "-" : $"{answer.Verdict}/{answer.Execution}/{answer.Path}/{answer.Copies}{(answer.Dispute.Length > 0 ? "/" + answer.Dispute : "")}";
        }

        var confirmation = state.Confirmation is null ? "-" : $"{state.Confirmation.Result}:{state.Confirmation.Code}:{state.Confirmation.SettledBy}";
        return $"{state.Status}:{state.Code} first={Answer(state.First)} recheck={Answer(state.Recheck)} dispute={Answer(state.Dispute)} confirmation={confirmation} expected={state.Expected} {state.Binding}";
    }

    #endregion

    #region Tools

    private static string Step(ProofStepData step)
    {
        var parts = new[] { step.Execution == "completed" ? "" : step.Execution, step.Refusal, step.Outcome, step.SettledBy, step.Dispute, step.Axioms.Count > 3 ? "extended" : "" };
        return string.Join(":", parts.Where(part => part.Length > 0));
    }

    private static string Confirmation(ProofRowSettlementData row)
    {
        return $"{row.ConfirmationResult}:{row.ConfirmationScope}:{row.ConfirmationCode}:{row.ConfirmationCopies}:{row.ConfirmationMachines}:{row.ConfirmationSettledBy}";
    }

    private static void Check(List<string> differences, string member, string? actual, string? expected)
    {
        if (actual != expected)
            differences.Add($"{member} is '{actual}', the contract says '{expected}'");
    }

    #endregion
}
