using OutWit.Controller.AI.Proof.Model.Certificate;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// A certificate as its settled state makes it: every word the settlement decides
/// (<see cref="ProofCertificateSettlement"/>), every member the presence rules leave out
/// (<see cref="ProofPresenceRules.Certificate"/>), every count of copies and machines, and every
/// fixed sentence, taken from the state, never from elsewhere. What only the run knows (the claim,
/// the inputs, the versions, each verification's program, ending, time, peak, caps and sandboxes,
/// the reader's recipe) is kept from the data. <see cref="ProofCertificateWriter"/> writes a
/// certificate only when it is what <see cref="Settle"/> makes of it.
/// </summary>
public static class ProofCertificateDocument
{
    #region Functions

    /// <summary>The certificate its state makes of the run's data.</summary>
    /// <param name="data">The run's data of the certificate.</param>
    /// <param name="state">The settled state of its steps.</param>
    /// <returns>A settled copy; the data is left as it was.</returns>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    public static ProofCertificateData Settle(ProofCertificateData data, ProofCertificateStateData state)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(state);

        var settlement = ProofCertificateSettlement.Settle(state);
        var demands = ProofPresenceRules.Certificate(state).Select(demand => demand.Member).ToHashSet(StringComparer.Ordinal);
        var certificate = data.Clone();

        certificate.Outcome = settlement.Outcome;
        certificate.Execution = settlement.Execution;
        certificate.Assurance = settlement.Assurance;
        certificate.AssuranceReasons = [.. settlement.AssuranceReasons];
        certificate.Refusal = settlement.RefusalCode.Length == 0 ? null : new ProofCertificateRefusalData
        {
            Code = settlement.RefusalCode,
            Where = settlement.RefusalWhere,
            Message = data.Refusal?.Code == settlement.RefusalCode ? data.Refusal.Message : ""
        };

        SettleClaim(certificate, state, demands);
        SettleDimensions(certificate, state, settlement, demands);
        SettleInputs(certificate, state, demands);
        if (demands.Contains(ProofPresenceRules.VERSIONS_PROFILE))
            certificate.Versions.Profile = null;

        SettleFast(certificate, state, settlement, demands);
        SettleFull(certificate, state, settlement, demands);
        SettleRecheck(certificate, demands);
        certificate.Messages = Messages(certificate, state, settlement);
        return certificate;
    }

    /// <summary>A step of a reader's recipe as one line of a POSIX shell (<see cref="ProofCertificateCommand.Line"/>).</summary>
    /// <param name="step">The step.</param>
    /// <returns>The line.</returns>
    /// <exception cref="ArgumentNullException">There is no step.</exception>
    /// <exception cref="ArgumentException">The step names a platform that is none of the three, or a variable whose name a shell does not take.</exception>
    public static string Command(ProofCertificateRecipeStepData step)
    {
        return ProofCertificateCommand.Line(step);
    }

    #endregion

    #region Tools

    private static void SettleClaim(ProofCertificateData certificate, ProofCertificateStateData state, HashSet<string> demands)
    {
        if (demands.Contains(ProofPresenceRules.THEOREM_AXIOMS))
        {
            foreach (var theorem in certificate.Claim.Theorems)
                theorem.Axioms = null;
        }

        if (demands.Contains(ProofPresenceRules.CHALLENGE_EXPORT_SHA256))
            certificate.Claim.Challenge.ExportSha256 = null;

        if (demands.Contains(ProofPresenceRules.CHALLENGE_EXPORT_BYTES))
            certificate.Claim.Challenge.ExportBytes = null;
    }

    private static void SettleDimensions(ProofCertificateData certificate, ProofCertificateStateData state, ProofCertificateSettlementData settlement, HashSet<string> demands)
    {
        var dimensions = certificate.Dimensions;
        dimensions.StatementIntegrity.Result = settlement.StatementIntegrity;
        dimensions.StatementIntegrity.Matcher = ProofDocumentWords.PROGRAM_COMPARATOR;
        dimensions.StatementIntegrity.IndependentMatchers = 0;

        // The settled state holds the statement as the full stage's comparator checked it, or as the
        // compiled form's check without a kernel did when it decides (its refusal, or a fast-only run).
        dimensions.StatementIntegrity.CheckedBy = settlement.CheckedBy;

        // The axioms used are the union the settled copies of the deciding step audited: its own list.
        var deciding = settlement.CheckedBy == ProofRunWords.STATEMENT_CHECK ? state.StatementCheck : state.Compare;
        dimensions.AxiomIntegrity.Result = settlement.AxiomIntegrity;
        dimensions.AxiomIntegrity.Used = demands.Contains(ProofPresenceRules.AXIOMS_USED) ? null : ProofAxioms.Canonical(deciding?.Axioms ?? []);
        if (demands.Contains(ProofPresenceRules.AXIOMS_NATIVE))
            dimensions.AxiomIntegrity.Native = null;

        dimensions.KernelVerification.Result = settlement.KernelVerification;
        dimensions.KernelVerification.Scope = settlement.KernelScope;
        dimensions.KernelVerification.Kernels = [.. dimensions.KernelVerification.Kernels.Where(kernel => Step(state, kernel.Verification) is not null)];
        foreach (var kernel in dimensions.KernelVerification.Kernels)
        {
            var step = Step(state, kernel.Verification)!;
            kernel.Outcome = step.Outcome;
            kernel.MachinesAgreed = step.MachinesAgreed;
        }

        dimensions.ExecutionIntegrity.Result = settlement.ExecutionIntegrity;
        dimensions.ExecutionIntegrity.Binding = settlement.Binding;
        dimensions.ExecutionIntegrity.Disputes = settlement.Disputes;
        dimensions.SourceProvenance.Result = ProofRunWords.DECLARED;
    }

    private static void SettleInputs(ProofCertificateData certificate, ProofCertificateStateData state, HashSet<string> demands)
    {
        certificate.Inputs.Form = state.Form;
        if (demands.Contains(ProofPresenceRules.INPUTS_EXPORT))
            certificate.Inputs.Export = null;

        if (state.Form != ProofRunWords.COMPILED)
            certificate.Inputs.Compiled = null;

        var export = certificate.Inputs.Export;
        if (export is null)
            return;

        if (demands.Contains(ProofPresenceRules.INPUTS_PRECHECK))
            export.Precheck = null;

        // The check without kernels runs on the export machines made from compiled files, and on no other.
        if (state.Form != ProofRunWords.COMPILED || export.Precheck is null)
            export.StatementCheck = null;

        // The pre-check's verdict is the one its copies settled: a code of its own, or accepted (an
        // export whose identity differs from the manifest's is refused by the caller of the reader,
        // and the reader's verdict stays its own).
        if (export.Precheck is not null && state.Precheck is { } precheck)
            export.Precheck.Verdict = ProofRunRefusals.PRECHECK_CODES.Contains(precheck.Refusal, StringComparer.Ordinal) ? precheck.Refusal : ProofResultWords.ACCEPTED;

        if (demands.Contains(ProofPresenceRules.INPUTS_VERIFIED) || export.Verified == false)
            export.Verified = null;
    }

    private static void SettleFast(ProofCertificateData certificate, ProofCertificateStateData state, ProofCertificateSettlementData settlement, HashSet<string> demands)
    {
        if (settlement.FastState != ProofRunWords.RUN || state.Fast is null)
        {
            certificate.Stages.Fast = new ProofCertificateFastData { State = ProofRunWords.NOT_RUN };
            return;
        }

        var fast = certificate.Stages.Fast;
        fast.State = ProofRunWords.RUN;
        fast.Outcome = settlement.FastOutcome;
        fast.Execution = state.Fast.Execution;
        fast.Modules ??= 0;
        fast.Copies = state.Fast.CopiesAsked;
        fast.MachinesAgreed = state.Fast.MachinesAgreed;
        fast.SettledBy = state.Fast.SettledBy;
        if (demands.Contains(ProofPresenceRules.STAGES_FAST_SECONDS))
            fast.Seconds = null;

        fast.Trusted = ProofSentences.FastTrusted(certificate.Versions.Mathlib, certificate.Versions.Profile?.Id ?? "");
    }

    private static void SettleFull(ProofCertificateData certificate, ProofCertificateStateData state, ProofCertificateSettlementData settlement, HashSet<string> demands)
    {
        if (settlement.FullState != ProofRunWords.RUN)
        {
            certificate.Stages.Full = new ProofCertificateFullData { State = ProofRunWords.NOT_RUN };
            return;
        }

        var full = certificate.Stages.Full;
        full.State = ProofRunWords.RUN;
        full.Outcome = settlement.FullOutcome;
        full.Trusted = ProofSentences.FULL_TRUSTED;
        if (demands.Contains(ProofPresenceRules.STAGES_FULL_DECLARATIONS))
            full.Declarations = null;

        // compare first, then kernel; a verification whose step never ran is not listed.
        full.Verifications =
        [
            .. ProofDocumentWords.FULL_VERIFICATIONS
                .Select(word => full.Verifications.FirstOrDefault(verification => verification.Verification == word))
                .OfType<ProofCertificateVerificationData>()
                .Where(verification => Step(state, verification.Verification) is not null)
        ];

        foreach (var verification in full.Verifications)
        {
            var step = Step(state, verification.Verification)!;
            verification.Outcome = step.Outcome;
            verification.Execution = step.Execution;
            verification.CopiesAsked = step.CopiesAsked;
            verification.CopiesCompleted = step.CopiesCompleted;
            verification.MachinesAgreed = step.MachinesAgreed;
            verification.SettledBy = step.SettledBy;
            if (demands.Contains(ProofPresenceRules.ENDINGS))
                verification.Ending = null;

            if (demands.Contains(ProofPresenceRules.PEAKS))
                verification.PeakBytes = null;

            var seconds = verification.Verification == ProofResultWords.COMPARE ? ProofPresenceRules.COMPARE_SECONDS : ProofPresenceRules.KERNEL_SECONDS;
            if (demands.Contains(seconds))
                verification.Seconds = null;
        }
    }

    private static void SettleRecheck(ProofCertificateData certificate, HashSet<string> demands)
    {
        var recheck = certificate.Recheck;
        var claim = certificate.Claim;
        recheck.ComparatorConfig.TheoremNames = [.. claim.Theorems.Select(theorem => theorem.Name)];
        recheck.ComparatorConfig.PermittedAxioms = [.. claim.PermittedAxioms];
        recheck.ComparatorConfig.EnableNanoda = false;
        recheck.NanodaConfig.PermittedAxioms = [.. claim.PermittedAxioms];
        recheck.NanodaConfig.AllowNative = claim.AllowNative;
        recheck.Artifacts = ProofSentences.RECHECK_ARTIFACTS;
        recheck.Warning = ProofSentences.RECHECK_WARNING;

        if (demands.Contains(ProofPresenceRules.RECIPE))
            recheck.Recipe = null;

        recheck.Commands = recheck.Recipe is null ? [] : [.. recheck.Recipe.Select(Command)];
        var compare = certificate.Stages.Full.Verifications.FirstOrDefault(verification => verification.Verification == ProofResultWords.COMPARE);
        recheck.MeasuredSeconds = demands.Contains(ProofPresenceRules.MEASURED_SECONDS) ? null : compare?.Seconds;
    }

    private static List<string> Messages(ProofCertificateData certificate, ProofCertificateStateData state, ProofCertificateSettlementData settlement)
    {
        var reasons = settlement.AssuranceReasons;
        var alarms = settlement.Alarms;
        var messages = new List<string> { ProofSentences.DECLARED };
        if (state.DefinesNotation)
            messages.Add(ProofSentences.NOTATION);

        if (reasons.Contains(ProofRunWords.ONE_KERNEL))
            messages.Add(ProofSentences.OneKernel(WhyNotKernel(state.Kernel)));

        // A required verification no machine of the group could hold, in the pipeline's order.
        foreach (var step in new[] { state.ProfilePinned ? null : state.Profile, state.ChallengeExport, state.ExportCompiled, Step(state, ProofResultWords.FAST),
                     Step(state, ProofResultWords.COMPARE), Step(state, ProofResultWords.KERNEL) })
        {
            if (step is null || step.Execution != ProofResultWords.UNAVAILABLE)
                continue;

            if (step.UnheldCap > 0)
                messages.Add(ProofSentences.Unheld(step.Step, step.UnheldCap));
            else if (step.UnheldNeed > 0)
                messages.Add(ProofSentences.UnheldNeed(step.Step, step.UnheldNeed));
        }

        if (reasons.Contains(ProofRunWords.COPIES_SHORT))
            messages.Add(ProofSentences.COPIES_SHORT);

        if (reasons.Contains(ProofRunWords.UNBOUND))
            messages.Add(ProofSentences.UNBOUND);

        if (reasons.Contains(ProofRunWords.FAST_ONLY))
            messages.Add(ProofSentences.FAST_ONLY);

        if (certificate.Dimensions.AxiomIntegrity.Native > 0)
            messages.Add(ProofSentences.NATIVE);

        if (alarms.Contains(ProofRunWords.KERNELS_DISAGREE))
            messages.Add(ProofSentences.KERNELS_DISAGREE);

        if (reasons.Contains(ProofRunWords.FAST_INCOMPLETE))
            messages.Add(ProofSentences.FAST_INCOMPLETE);

        if (alarms.Contains(ProofRunWords.STAGES_DISAGREE))
            messages.Add(settlement.FullOutcome == ProofResultWords.ACCEPTED ? ProofSentences.STAGES_DISAGREE : ProofSentences.STAGES_DISAGREE_REJECTED);

        return messages;
    }

    private static string WhyNotKernel(ProofStepData? kernel)
    {
        if (kernel is null)
            return ProofResultWords.UNAVAILABLE;

        if (kernel.Execution != ProofResultWords.COMPLETED)
            return kernel.Execution;

        if (ProofRunWords.DISPUTES_STANDING.Contains(kernel.Dispute, StringComparer.Ordinal))
            return ProofRunWords.DISPUTED;

        return kernel.Refusal.Length > 0 ? kernel.Refusal : kernel.Outcome;
    }

    private static ProofStepData? Step(ProofCertificateStateData state, string verification)
    {
        return verification switch
        {
            ProofResultWords.COMPARE => state.Stages != ProofRunWords.FAST ? state.Compare : null,
            ProofResultWords.KERNEL => state.Stages != ProofRunWords.FAST ? state.Kernel : null,
            ProofResultWords.FAST => state.Form == ProofRunWords.COMPILED && state.Stages != ProofRunWords.FULL ? state.Fast : null,
            _ => null
        };
    }

    #endregion
}
