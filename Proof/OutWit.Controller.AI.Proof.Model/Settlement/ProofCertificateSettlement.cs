using static OutWit.Controller.AI.Proof.Model.Settlement.ProofSteps;

namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// The settlement of a <c>replay</c>'s certificate: one pure function from the settled state of
/// its steps to its mathematical outcome, its execution, its assurance with the reasons, its
/// refusal, its alarms, the state of each stage and the words of its dimensions. The certificate,
/// the report and the integrity document read the same result, so no document reads the copies
/// another way.
/// <para>
/// What decides the outcome, first to last: a preparation that did not complete, refused or is
/// disputed (the profile, the challenge's export, the compiled form's export), each stopping
/// everything after it; the compiled form's statement check, whose settled refusal ends the job in
/// every <c>stages</c>; the earliest refusal of the input among the fast stage, the caps and the
/// pre-check; a rejection <c>compare</c> settled, which stands without <c>kernel</c> and over its
/// dispute, unless it is Lean's kernel rejecting what nanoda accepted (no rejection: the kernels
/// disagree); a dispute that stands in <c>fast</c>, <c>compare</c> or <c>kernel</c>; <c>kernel</c>'s
/// rejection of what <c>compare</c> accepted (<c>kernels_disagree</c>); and last what the stages
/// accepted. A kernel's verdict never stands alone: without <c>compare</c>'s answer the full stage
/// is undetermined; and a fast-only run accepts only with the statement check's pass.
/// </para>
/// </summary>
public static class ProofCertificateSettlement
{
    #region Functions

    /// <summary>Settles a certificate.</summary>
    /// <param name="state">The settled state of its steps.</param>
    /// <returns>What the state comes to.</returns>
    /// <exception cref="ArgumentNullException">There is no state.</exception>
    public static ProofCertificateSettlementData Settle(ProofCertificateStateData state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var decision = Decide(state);
        var outcome = decision.Outcome;
        var reasons = decision.Disputed ? [] : Reasons(state, decision);

        return new ProofCertificateSettlementData
        {
            Outcome = outcome,
            Execution = Execution(state),
            Assurance = decision.Disputed ? ProofRunWords.DISPUTED : reasons.Count == 0 ? ProofRunWords.COMPLETE : ProofRunWords.PARTIAL,
            AssuranceReasons = reasons,
            RefusalCode = decision.Refusal?.Refusal ?? "",
            RefusalWhere = decision.Refusal is null ? "" : ProofRunRefusals.PlaceOf(decision.Refusal.Refusal),
            Alarms = Alarms(state),
            FullState = FullRan(state) ? ProofRunWords.RUN : ProofRunWords.NOT_RUN,
            FullOutcome = FullRan(state) ? FullOutcome(state) : null,
            FastState = FastRan(state) ? ProofRunWords.RUN : ProofRunWords.NOT_RUN,
            FastOutcome = FastRan(state) ? FastOutcome(state) : null,
            StatementIntegrity = StatementIntegrity(state),
            AxiomIntegrity = AxiomIntegrity(state),
            KernelVerification = KernelVerification(state),
            KernelScope = FullRequired(state) ? ProofRunWords.CLOSURE : ProofRunWords.PROJECT,
            ExecutionIntegrity = ExecutionIntegrity(state),
            Binding = state.Binding,
            Disputes = Ran(state).Count(step => step.Step != ProofRunRefusals.CAPS && !string.IsNullOrEmpty(step.Dispute)),
            CheckedBy = StatementIntegrity(state) == ProofRunWords.NOT_CHECKED ? null : CheckDecides(state) ? ProofRunWords.STATEMENT_CHECK : ProofResultWords.COMPARE
        };
    }

    #endregion

    #region Tools

    private static Decision Decide(ProofCertificateStateData state)
    {
        var deciding = new List<ProofStepData>();
        var preparations = new List<ProofStepData?>();
        if (!state.ProfilePinned)
            preparations.Add(state.Profile);

        preparations.Add(state.ChallengeExport);
        if (state.Form == ProofRunWords.COMPILED)
            preparations.Add(state.ExportCompiled);

        // A preparation every later step needs: the first that did not settle stops the run there.
        foreach (var step in preparations)
        {
            if (step is null || Failed(step))
                return Decision.Undetermined(deciding);

            deciding.Add(step);
            if (Refused(step))
                return Decision.Refuse(step, deciding);

            if (Disputed(step))
                return Decision.Dispute(deciding);
        }

        // The statement check's refusal ends a compiled form's run before either stage: a refusal needs no kernel.
        var check = StatementCheck(state);
        if (Rejected(check))
            return Decision.Answer(check!.Outcome, [.. deciding, check!]);

        var full = FullRequired(state);
        var fast = FastRequired(state) ? state.Fast : null;
        var precheck = full ? state.Precheck : null;
        var compare = full ? state.Compare : null;
        var kernel = full ? state.Kernel : null;

        // The input refused before any kernel: the earliest refusal in the pipeline's order.
        foreach (var step in new[] { fast, full ? state.Caps : null, precheck })
        {
            if (Refused(step))
                return Decision.Refuse(step!, [.. deciding, step!]);
        }

        // Compare's rejection stands without Kernel, and over a dispute of Kernel or of the fast stage;
        // Lean's kernel rejecting what nanoda accepted is the kernels' disagreement, not a rejection.
        var kernelsDisagree = LeanAloneRejects(compare, kernel);
        if (Rejected(compare) && !kernelsDisagree)
            return Decision.Answer(compare!.Outcome, [.. deciding, .. Present(precheck, compare)]);

        if (Disputed(fast) || Disputed(compare) || Disputed(kernel) || (!full && Disputed(check)))
            return Decision.Dispute(deciding);

        if (kernelsDisagree)
            return Decision.Undetermined([.. deciding, .. Present(precheck, compare, kernel)]);

        if (Accepted(compare) && Rejected(kernel))
            return Decision.Answer(kernel!.Outcome, [.. deciding, .. Present(precheck, compare, kernel)]);

        var all = new List<ProofStepData>([.. deciding, .. Present(fast, precheck, compare, kernel)]);
        if (!full)
        {
            // The fast stage accepts only with the statement check's pass: replayed modules say nothing of
            // the statement. The check is a required step of such a run, and its copies count.
            List<ProofStepData> fastOnly = [.. all, .. Present(check)];
            if (!Answered(fast) || (Accepted(fast) && !Accepted(check)))
                return Decision.Undetermined(fastOnly);

            return Decision.Answer(fast!.Outcome, fastOnly);
        }

        // The full stage needs Compare's answer: a kernel's verdict never stands alone.
        if (!Accepted(compare))
            return Decision.Undetermined(all);

        // Both stages: the fast stage's rejection beside an accepted full stage is no certificate.
        if (fast is not null && Rejected(fast))
            return Decision.Undetermined(all);

        return Decision.Answer(ProofResultWords.ACCEPTED, all);
    }

    private static List<string> Reasons(ProofCertificateStateData state, Decision decision)
    {
        var full = FullRequired(state);
        var accepted = decision.Outcome == ProofResultWords.ACCEPTED;
        var reasons = new HashSet<string>(StringComparer.Ordinal);

        if (accepted && full && !Accepted(state.Kernel))
            reasons.Add(ProofRunWords.ONE_KERNEL);

        if (decision.Deciding.Any(step => Settled(step) && step.SettledBy == ProofRunWords.ONE_COPY))
            reasons.Add(ProofRunWords.COPIES_SHORT);

        if (state.Binding != ProofRunWords.BOUND)
            reasons.Add(ProofRunWords.UNBOUND);

        // A fast-only run's answer is the fast stage's; a refusal of the statement check ended the run
        // before it and needs no kernel.
        if (!full && decision.Answered && !Rejected(StatementCheck(state)))
            reasons.Add(ProofRunWords.FAST_ONLY);

        if (accepted && full && FastRequired(state) && !Accepted(state.Fast))
            reasons.Add(ProofRunWords.FAST_INCOMPLETE);

        return [.. ProofRunWords.ASSURANCE_REASONS.Where(reasons.Contains)];
    }

    private static string Execution(ProofCertificateStateData state)
    {
        // The caps and the pre-check have no execution of their own: the host computes the one, and
        // the other runs inside each copy of compare and kernel, whose executions carry it.
        var failed = Ran(state).FirstOrDefault(step => step.Step != ProofRunRefusals.CAPS && step.Step != ProofRunRefusals.PRECHECK && Failed(step));
        return failed?.Execution ?? ProofResultWords.COMPLETED;
    }

    private static List<string> Alarms(ProofCertificateStateData state)
    {
        var full = FullRequired(state);
        var compare = full ? state.Compare : null;
        var kernel = full ? state.Kernel : null;
        var fast = FastRequired(state) ? state.Fast : null;
        var ran = Ran(state);
        var alarms = new HashSet<string>(StringComparer.Ordinal);

        var check = StatementCheck(state);
        if (Disputed(state.Form == ProofRunWords.COMPILED ? state.ExportCompiled : null) || Disputed(fast) || Disputed(compare) || Disputed(kernel)
            || (CheckRequired(state) && Disputed(check)))
            alarms.Add(ProofRunWords.DISPUTED);

        if ((Accepted(compare) && Rejected(kernel)) || (Rejected(compare) && compare!.Outcome == ProofResultWords.KERNEL_REJECTED && Accepted(kernel)))
            alarms.Add(ProofRunWords.KERNELS_DISAGREE);

        // The stages settled opposite answers, either way: a fast rejection beside an accepted full
        // stage (no certificate), or a fast acceptance beside the full stage's rejection (which stands).
        var fullOutcome = FullOutcome(state);
        if (full && fast is not null && ((Rejected(fast) && fullOutcome == ProofResultWords.ACCEPTED) || (Accepted(fast) && IsRejection(fullOutcome))))
            alarms.Add(ProofRunWords.STAGES_DISAGREE);

        // Two machines made a profile, or a challenge's export, that differ: settled by three more or not.
        var profile = state.ProfilePinned ? null : state.Profile;
        if (Differed(profile) || (Refused(profile) && profile!.Refusal == ProofRunRefusals.PROFILE_UNAVAILABLE && Standing(profile)))
            alarms.Add(ProofRunWords.PROFILE_DISAGREE);

        if (Differed(state.ChallengeExport) || (Refused(state.ChallengeExport) && state.ChallengeExport!.Refusal == ProofRunRefusals.CHALLENGE_MISMATCH))
            alarms.Add(ProofRunWords.CHALLENGE_EXPORT_DISAGREE);

        if (full && Accepted(state.Precheck) && new[] { compare, kernel }.Any(step => step?.Execution is ProofResultWords.TIMEOUT or ProofResultWords.MEMORY_CAP or ProofResultWords.CRASHED))
            alarms.Add(ProofRunWords.CAP_ON_PASSED_EXPORT);

        if (ran.Any(step => Settled(step) && step.MachinesAgreed < 2))
            alarms.Add(ProofRunWords.MACHINES_BELOW_TWO);

        if (state.Binding != ProofRunWords.BOUND)
            alarms.Add(ProofRunWords.NOT_BOUND);

        // The check without a kernel and compare are one function on the same bytes: they cannot settle
        // differently, nor can copies that made the same export disagree on the check, without a fault or a lie.
        if (check is not null && ((!string.IsNullOrEmpty(check.Dispute) && !Differed(state.ExportCompiled))
                                  || (Accepted(check) && Answered(compare) && compare!.Outcome is ProofResultWords.STATEMENT_MISMATCH or ProofResultWords.AXIOMS_REFUSED)))
            alarms.Add(ProofRunWords.STATEMENT_CHECKS_DISAGREE);

        return [.. ProofRunWords.ALARMS.Where(alarms.Contains)];
    }

    private static bool FullRan(ProofCertificateStateData state)
    {
        return FullRequired(state) && (state.Compare is not null || state.Kernel is not null);
    }

    private static bool FastRan(ProofCertificateStateData state)
    {
        return FastRequired(state) && state.Fast is not null;
    }

    private static string FastOutcome(ProofCertificateStateData state)
    {
        var fast = state.Fast;
        if (!Answered(fast))
            return ProofResultWords.UNDETERMINED;

        // A fast-only run's acceptance needs the statement check's pass.
        return Accepted(fast) && !FullRequired(state) && !Accepted(StatementCheck(state)) ? ProofResultWords.UNDETERMINED : fast!.Outcome;
    }

    private static string FullOutcome(ProofCertificateStateData state)
    {
        var compare = state.Compare;
        var kernel = state.Kernel;
        if (LeanAloneRejects(compare, kernel))
            return ProofResultWords.UNDETERMINED;

        if (Rejected(compare))
            return compare!.Outcome;

        if (Disputed(compare) || Disputed(kernel))
            return ProofResultWords.UNDETERMINED;

        if (Accepted(compare))
            return Rejected(kernel) ? kernel!.Outcome : ProofResultWords.ACCEPTED;

        return ProofResultWords.UNDETERMINED;
    }

    private static bool IsRejection(string outcome)
    {
        return outcome is ProofResultWords.KERNEL_REJECTED or ProofResultWords.STATEMENT_MISMATCH or ProofResultWords.AXIOMS_REFUSED;
    }

    private static string StatementIntegrity(ProofCertificateStateData state)
    {
        // The statement check decides when its refusal ended the job, or in a fast-only run.
        var check = StatementCheck(state);
        if (CheckDecides(state))
            return check!.Outcome == ProofResultWords.STATEMENT_MISMATCH ? ProofRunWords.MISMATCH : ProofRunWords.MATCHED;

        if (!FullRequired(state))
            return ProofRunWords.NOT_CHECKED;

        var compare = state.Compare;
        if (!Answered(compare))
            return ProofRunWords.NOT_CHECKED;

        return compare!.Outcome == ProofResultWords.STATEMENT_MISMATCH ? ProofRunWords.MISMATCH : ProofRunWords.MATCHED;
    }

    private static string AxiomIntegrity(ProofCertificateStateData state)
    {
        var deciding = CheckDecides(state) ? StatementCheck(state) : FullRequired(state) ? state.Compare : null;
        if (!Answered(deciding))
            return ProofRunWords.NOT_CHECKED;

        // The comparator checks the statement before it audits the axioms: a mismatch leaves the
        // audit unrun.
        return deciding!.Outcome switch
        {
            ProofResultWords.AXIOMS_REFUSED => ProofRunWords.REFUSED,
            ProofResultWords.STATEMENT_MISMATCH => ProofRunWords.NOT_CHECKED,
            _ => ProofAxioms.AreStandard(deciding.Axioms ?? []) ? ProofRunWords.STANDARD : ProofRunWords.EXTENDED
        };
    }

    private static string KernelVerification(ProofCertificateStateData state)
    {
        // A refusal of the statement check ends the job before any kernel.
        if (Rejected(StatementCheck(state)))
            return ProofRunWords.NOT_CHECKED;

        if (!FullRequired(state))
        {
            var fast = FastRequired(state) ? state.Fast : null;
            return Rejected(fast) ? ProofRunWords.REJECTED : Accepted(fast) ? ProofRunWords.ONE_KERNEL : ProofRunWords.NOT_CHECKED;
        }

        // Lean's kernel rejecting what nanoda accepted is no rejection: the kernels disagree. nanoda's rejection of what
        // compare accepted stays a rejection.
        var compare = state.Compare;
        if (LeanAloneRejects(compare, state.Kernel))
            return ProofRunWords.DISAGREE;

        if ((Answered(compare) && compare!.Outcome == ProofResultWords.KERNEL_REJECTED) || Rejected(state.Kernel))
            return ProofRunWords.REJECTED;

        if (!Accepted(compare))
            return ProofRunWords.NOT_CHECKED;

        return Accepted(state.Kernel) ? ProofRunWords.TWO_KERNELS : ProofRunWords.ONE_KERNEL;
    }

    private static string ExecutionIntegrity(ProofCertificateStateData state)
    {
        var ran = Ran(state).Where(step => step.Step != ProofRunRefusals.CAPS).ToList();
        if (ran.Any(Standing))
            return ProofRunWords.DISPUTED;

        var settled = ran.Where(Settled).ToList();
        if (settled.Count == 0)
            return ProofRunWords.NONE;

        var twoMachines = state.Binding == ProofRunWords.BOUND
                          && settled.All(step => step.SettledBy is ProofRunWords.COPIES or ProofRunWords.DISPUTE && step.MachinesAgreed >= 2);

        return twoMachines ? ProofRunWords.TWO_MACHINES : ProofRunWords.ONE_MACHINE;
    }

    private static IEnumerable<ProofStepData> Present(params ProofStepData?[] steps)
    {
        return steps.OfType<ProofStepData>();
    }

    #endregion

    #region Types

    /// <summary>What decided the outcome, and the steps the decision rests on.</summary>
    /// <param name="Outcome">The mathematical outcome.</param>
    /// <param name="Deciding">The steps the decision rests on: their copies decide the assurance.</param>
    /// <param name="Refusal">The step whose refusal decided; null otherwise.</param>
    /// <param name="Disputed">Whether a dispute that stands decided.</param>
    /// <param name="Answered">Whether a settled answer decided (an acceptance or a rejection).</param>
    private sealed record Decision(string Outcome, List<ProofStepData> Deciding, ProofStepData? Refusal, bool Disputed, bool Answered)
    {
        public static Decision Undetermined(List<ProofStepData> deciding)
        {
            return new Decision(ProofResultWords.UNDETERMINED, deciding, null, false, false);
        }

        public static Decision Refuse(ProofStepData step, List<ProofStepData> deciding)
        {
            return new Decision(ProofResultWords.UNDETERMINED, deciding, step, false, false);
        }

        public static Decision Dispute(List<ProofStepData> deciding)
        {
            return new Decision(ProofResultWords.UNDETERMINED, deciding, null, true, false);
        }

        public static Decision Answer(string outcome, List<ProofStepData> deciding)
        {
            return new Decision(outcome, deciding, null, false, true);
        }
    }

    #endregion
}
