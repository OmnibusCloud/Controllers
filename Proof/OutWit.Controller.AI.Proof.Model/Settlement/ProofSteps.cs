namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// How a settled step reads: whether it completed, refused, has a dispute that stands, or settled
/// an answer, and which steps a certificate's state requires. One place, so that the settlement
/// and the presence rules read a step the same way.
/// </summary>
internal static class ProofSteps
{
    #region Functions

    /// <summary>Whether the step ran and did not complete: a cap, a crash, <c>unsupported</c>, <c>unavailable</c>, a cancel.</summary>
    /// <param name="step">The step; null when it never ran.</param>
    /// <returns>True for a step that ran and did not complete.</returns>
    public static bool Failed(ProofStepData? step)
    {
        return step is not null && step.Execution != ProofResultWords.COMPLETED;
    }

    /// <summary>Whether the step completed with a refusal (a pre-check code, or one a certificate states).</summary>
    /// <param name="step">The step.</param>
    /// <returns>True for a settled refusal.</returns>
    public static bool Refused(ProofStepData? step)
    {
        return step is not null && step.Execution == ProofResultWords.COMPLETED && !string.IsNullOrEmpty(step.Refusal);
    }

    /// <summary>Whether the step's copies disagreed and three more machines did not settle it (and no refusal says so instead).</summary>
    /// <param name="step">The step.</param>
    /// <returns>True for a dispute that stands.</returns>
    public static bool Disputed(ProofStepData? step)
    {
        return step is not null && step.Execution == ProofResultWords.COMPLETED && !Refused(step) && Standing(step);
    }

    /// <summary>Whether the step's dispute round, if it had one, left the dispute standing.</summary>
    /// <param name="step">The step.</param>
    /// <returns>True when its dispute stands.</returns>
    public static bool Standing(ProofStepData? step)
    {
        return step is not null && ProofRunWords.DISPUTES_STANDING.Contains(step.Dispute, StringComparer.Ordinal);
    }

    /// <summary>
    /// Whether the step's copies gave answers that differ: three more machines then settled it
    /// (<c>resolved</c>) or found no majority. A package short of answers that more machines answered
    /// alike did not differ.
    /// </summary>
    /// <param name="step">The step.</param>
    /// <returns>True when its copies differed.</returns>
    public static bool Differed(ProofStepData? step)
    {
        return step is not null && step.Dispute is ProofRunWords.RESOLVED or ProofRunWords.NO_MAJORITY;
    }

    /// <summary>Whether the step settled an answer: it completed, refused nothing, and no dispute stands.</summary>
    /// <param name="step">The step.</param>
    /// <returns>True for a settled answer.</returns>
    public static bool Answered(ProofStepData? step)
    {
        return step is not null && step.Execution == ProofResultWords.COMPLETED && !Refused(step) && !Standing(step);
    }

    /// <summary>Whether the step settled <c>accepted</c> (for a step that makes something: it made it, or passed).</summary>
    /// <param name="step">The step.</param>
    /// <returns>True for a settled acceptance.</returns>
    public static bool Accepted(ProofStepData? step)
    {
        return Answered(step) && step!.Outcome == ProofResultWords.ACCEPTED;
    }

    /// <summary>Whether the step settled a rejection: <c>kernel_rejected</c>, <c>statement_mismatch</c> or <c>axioms_refused</c>.</summary>
    /// <param name="step">The step.</param>
    /// <returns>True for a settled rejection.</returns>
    public static bool Rejected(ProofStepData? step)
    {
        return Answered(step) && step!.Outcome is ProofResultWords.KERNEL_REJECTED or ProofResultWords.STATEMENT_MISMATCH or ProofResultWords.AXIOMS_REFUSED;
    }

    /// <summary>Whether the step settled something a document can state: an answer or a refusal, the host's own steps left out.</summary>
    /// <param name="step">The step.</param>
    /// <returns>True for a step that settled on copies.</returns>
    public static bool Settled(ProofStepData? step)
    {
        return step is not null && step.Step != ProofRunRefusals.CAPS && (Answered(step) || Refused(step));
    }

    /// <summary>Whether the state's job takes the fast stage: the compiled form with <c>stages</c> <c>fast</c> or <c>both</c>.</summary>
    /// <param name="state">The state.</param>
    /// <returns>True when the fast stage is required.</returns>
    public static bool FastRequired(ProofCertificateStateData state)
    {
        return state.Form == ProofRunWords.COMPILED && state.Stages is ProofRunWords.FAST or ProofRunWords.BOTH;
    }

    /// <summary>Whether the state's job takes the full stage: every <c>stages</c> but <c>fast</c>.</summary>
    /// <param name="state">The state.</param>
    /// <returns>True when the full stage is required.</returns>
    public static bool FullRequired(ProofCertificateStateData state)
    {
        return state.Stages != ProofRunWords.FAST;
    }

    /// <summary>
    /// The steps the job requires that ran, in the pipeline's order (the caps after the fast stage,
    /// before the pre-check): the profile unless it is pinned, the challenge's export, the compiled
    /// form's export, its statement check when the job requires it (<see cref="CheckRequired"/>), the
    /// fast stage, the caps, the pre-check, <c>compare</c> and <c>kernel</c>.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The steps that ran, in order.</returns>
    public static List<ProofStepData> Ran(ProofCertificateStateData state)
    {
        var full = FullRequired(state);
        var steps = new[]
        {
            state.ProfilePinned ? null : state.Profile,
            state.ChallengeExport,
            state.Form == ProofRunWords.COMPILED ? state.ExportCompiled : null,
            CheckRequired(state) ? state.StatementCheck : null,
            FastRequired(state) ? state.Fast : null,
            full ? state.Caps : null,
            full ? state.Precheck : null,
            full ? state.Compare : null,
            full ? state.Kernel : null
        };

        return [.. steps.OfType<ProofStepData>()];
    }

    /// <summary>The compiled form's statement check without a kernel; null in the export form and when it never ran.</summary>
    /// <param name="state">The state.</param>
    /// <returns>The step.</returns>
    public static ProofStepData? StatementCheck(ProofCertificateStateData state)
    {
        return state.Form == ProofRunWords.COMPILED ? state.StatementCheck : null;
    }

    /// <summary>
    /// Whether the statement check is a step the job requires: its settled refusal ends a run of any
    /// <c>stages</c> (a refusal needs no kernel), and a fast-only run accepts only with its pass. Under
    /// <c>full</c> and <c>both</c> a pass claims nothing: <c>compare</c> checks the statement again.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>True when the check is required.</returns>
    public static bool CheckRequired(ProofCertificateStateData state)
    {
        var check = StatementCheck(state);
        return check is not null && (Rejected(check) || !FullRequired(state));
    }

    /// <summary>
    /// Whether the statement check, not <c>compare</c>, says the statement's and the axioms' dimensions:
    /// its refusal ended the job, or it passed in a fast-only run.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>True when the check decides them.</returns>
    public static bool CheckDecides(ProofCertificateStateData state)
    {
        var check = StatementCheck(state);
        return Rejected(check) || (!FullRequired(state) && Accepted(check));
    }

    /// <summary>
    /// Whether Lean's kernel, inside <c>compare</c>, rejected what nanoda accepted. Lean's kernel gives up
    /// on a deep unfolding with the words of a rejection, so this is the kernels' disagreement, an alarm,
    /// and never the proof's rejection.
    /// </summary>
    /// <param name="compare">The settled <c>compare</c>.</param>
    /// <param name="kernel">The settled <c>kernel</c>.</param>
    /// <returns>True when the comparator's kernel alone rejected.</returns>
    public static bool LeanAloneRejects(ProofStepData? compare, ProofStepData? kernel)
    {
        return Rejected(compare) && compare!.Outcome == ProofResultWords.KERNEL_REJECTED && Accepted(kernel);
    }

    #endregion
}
