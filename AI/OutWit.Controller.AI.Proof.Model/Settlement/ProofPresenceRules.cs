using static OutWit.Controller.AI.Proof.Model.Settlement.ProofSteps;

namespace OutWit.Controller.AI.Proof.Model.Settlement;

/// <summary>
/// Which members a document leaves out for a state: the one place that says it. A run that ends
/// early still writes a valid certificate, and a member a step computes is null when that step
/// never ran or none of its copies completed: no placeholder digest, no exit code a program did
/// not give, no measurement nobody made. A <c>check</c> row that no Lean process answered has no
/// path, no execution and no heartbeats. The writers of the documents null what these rules
/// name; <see cref="Violations(ProofCertificateSettlementData, IReadOnlyList{ProofPresenceData})"/>
/// holds a settlement to them.
/// </summary>
public static class ProofPresenceRules
{
    #region Constants

    /// <summary>A demand: the member is null.</summary>
    public const string NULL = "null";

    /// <summary>A demand: the member is an empty list.</summary>
    public const string EMPTY = "empty";

    /// <summary><c>versions.profile</c>.</summary>
    public const string VERSIONS_PROFILE = "versions.profile";

    /// <summary><c>claim.challenge.export_sha256</c>.</summary>
    public const string CHALLENGE_EXPORT_SHA256 = "claim.challenge.export_sha256";

    /// <summary><c>claim.challenge.export_bytes</c>.</summary>
    public const string CHALLENGE_EXPORT_BYTES = "claim.challenge.export_bytes";

    /// <summary><c>claim.theorems[].axioms</c>.</summary>
    public const string THEOREM_AXIOMS = "claim.theorems.axioms";

    /// <summary><c>inputs.export</c>.</summary>
    public const string INPUTS_EXPORT = "inputs.export";

    /// <summary><c>inputs.export.precheck</c>.</summary>
    public const string INPUTS_PRECHECK = "inputs.export.precheck";

    /// <summary><c>inputs.export.verified</c>.</summary>
    public const string INPUTS_VERIFIED = "inputs.export.verified";

    /// <summary><c>stages.fast</c>: its state.</summary>
    public const string STAGES_FAST = "stages.fast";

    /// <summary><c>stages.fast.outcome</c>.</summary>
    public const string STAGES_FAST_OUTCOME = "stages.fast.outcome";

    /// <summary><c>stages.fast.seconds</c>.</summary>
    public const string STAGES_FAST_SECONDS = "stages.fast.seconds";

    /// <summary><c>stages.full</c>: its state.</summary>
    public const string STAGES_FULL = "stages.full";

    /// <summary><c>stages.full.outcome</c>.</summary>
    public const string STAGES_FULL_OUTCOME = "stages.full.outcome";

    /// <summary><c>stages.full.declarations</c>.</summary>
    public const string STAGES_FULL_DECLARATIONS = "stages.full.declarations";

    /// <summary><c>dimensions.statement_integrity</c>: its result.</summary>
    public const string STATEMENT_INTEGRITY = "dimensions.statement_integrity";

    /// <summary><c>dimensions.axiom_integrity</c>: its result.</summary>
    public const string AXIOM_INTEGRITY = "dimensions.axiom_integrity";

    /// <summary><c>dimensions.axiom_integrity.used</c>.</summary>
    public const string AXIOMS_USED = "dimensions.axiom_integrity.used";

    /// <summary><c>dimensions.axiom_integrity.native</c>.</summary>
    public const string AXIOMS_NATIVE = "dimensions.axiom_integrity.native";

    /// <summary><c>dimensions.kernel_verification</c>: its result.</summary>
    public const string KERNEL_VERIFICATION = "dimensions.kernel_verification";

    /// <summary><c>dimensions.execution_integrity</c>: its result.</summary>
    public const string EXECUTION_INTEGRITY = "dimensions.execution_integrity";

    /// <summary><c>recheck.recipe</c>.</summary>
    public const string RECIPE = "recheck.recipe";

    /// <summary><c>recheck.commands</c>.</summary>
    public const string COMMANDS = "recheck.commands";

    /// <summary><c>recheck.measured_seconds</c>.</summary>
    public const string MEASURED_SECONDS = "recheck.measured_seconds";

    /// <summary>A row's <c>verdict</c>.</summary>
    public const string ROW_VERDICT = "verdict";

    /// <summary>A row's <c>execution</c>.</summary>
    public const string ROW_EXECUTION = "execution";

    /// <summary>A row's <c>path</c>.</summary>
    public const string ROW_PATH = "path";

    /// <summary>A row's <c>heartbeats</c>.</summary>
    public const string ROW_HEARTBEATS = "heartbeats";

    /// <summary>A row's <c>error</c>.</summary>
    public const string ROW_ERROR = "error";

    /// <summary>A row's <c>axioms</c>.</summary>
    public const string ROW_AXIOMS = "axioms";

    /// <summary>A row's <c>export_sha256</c>.</summary>
    public const string ROW_EXPORT_SHA256 = "export_sha256";

    /// <summary>A row's <c>confirmation.result</c>.</summary>
    public const string ROW_CONFIRMATION = "confirmation.result";

    /// <summary>A row's <c>counted</c>.</summary>
    public const string ROW_COUNTED = "counted";

    /// <summary>A row's <c>recheck</c>.</summary>
    public const string ROW_RECHECK = "recheck";

    /// <summary>A row's <c>expected_agreement</c>.</summary>
    public const string ROW_EXPECTED_AGREEMENT = "expected_agreement";

    /// <summary>A verification's <c>ending</c>, of <c>compare</c> and of <c>kernel</c>.</summary>
    public const string ENDINGS = "stages.full.verifications.ending";

    /// <summary>A verification's <c>peak_bytes</c>, of <c>compare</c> and of <c>kernel</c>.</summary>
    public const string PEAKS = "stages.full.verifications.peak_bytes";

    /// <summary><c>compare</c>'s <c>seconds</c>.</summary>
    public const string COMPARE_SECONDS = "stages.full.verifications.compare.seconds";

    /// <summary><c>kernel</c>'s <c>seconds</c>.</summary>
    public const string KERNEL_SECONDS = "stages.full.verifications.kernel.seconds";

    #endregion

    #region Functions

    /// <summary>What the contract demands of a certificate's members for a state.</summary>
    /// <param name="state">The settled state.</param>
    /// <returns>Every demand, each member once.</returns>
    /// <exception cref="ArgumentNullException">There is no state.</exception>
    public static IReadOnlyList<ProofPresenceData> Certificate(ProofCertificateStateData state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var demands = new Dictionary<string, string>(StringComparer.Ordinal);
        var full = FullRequired(state);
        var fast = FastRequired(state);

        if (!state.ProfilePinned && !Accepted(state.Profile))
            demands[VERSIONS_PROFILE] = NULL;

        if (!Accepted(state.ChallengeExport))
        {
            demands[CHALLENGE_EXPORT_SHA256] = NULL;
            demands[CHALLENGE_EXPORT_BYTES] = NULL;
        }

        if (state.Form == ProofRunWords.COMPILED && !Accepted(state.ExportCompiled))
            demands[INPUTS_EXPORT] = NULL;

        if (!fast || state.Fast is null)
            NotRun(demands, STAGES_FAST, STAGES_FAST_OUTCOME);
        else if (Failed(state.Fast))
            demands[STAGES_FAST_SECONDS] = NULL;

        // A fast-only certificate has no recipe; neither has one whose compare did not answer. The
        // statement and the axioms are then said only by the compiled form's check when it decides.
        var compare = full ? state.Compare : null;
        if (!Answered(compare))
            NoCompare(demands, compare, CheckDecides(state));

        if (!full)
            NotRun(demands, STAGES_FULL, STAGES_FULL_OUTCOME);
        else
            Full(demands, state);

        if (!Ran(state).Any(Settled))
            demands[EXECUTION_INTEGRITY] = ProofRunWords.NONE;

        return [.. demands.Select(demand => new ProofPresenceData { Member = demand.Key, Demand = demand.Value })];
    }

    /// <summary>
    /// What the contract demands of a <c>check</c> row's members for its settled words: a row that
    /// is not <c>ok</c> has no verdict, execution, path or measure; a row without a path or whose
    /// process did not complete has no heartbeats; a row that is not accepted has no export digest,
    /// no confirmation and nothing counted.
    /// </summary>
    /// <param name="row">The row's settled words.</param>
    /// <returns>Every demand, each member once.</returns>
    /// <exception cref="ArgumentNullException">There is no row.</exception>
    public static IReadOnlyList<ProofPresenceData> Row(ProofRowSettlementData row)
    {
        ArgumentNullException.ThrowIfNull(row);

        var demands = new Dictionary<string, string>(StringComparer.Ordinal);
        if (row.Status != ProofRunWords.OK)
        {
            demands[ROW_VERDICT] = ProofResultWords.NONE;
            demands[ROW_EXECUTION] = ProofResultWords.NONE;
            demands[ROW_PATH] = ProofResultWords.NONE;
            demands[ROW_ERROR] = NULL;
            demands[ROW_AXIOMS] = EMPTY;
            demands[ROW_EXPECTED_AGREEMENT] = ProofRunWords.NOT_APPLICABLE;
            if (row.Status != ProofRunWords.DISPUTED)
                demands[ROW_RECHECK] = NULL;
        }

        if (row.Path == ProofResultWords.NONE || row.Execution != ProofResultWords.COMPLETED)
            demands[ROW_HEARTBEATS] = NULL;

        if (row.Verdict != ProofResultWords.ACCEPTED)
        {
            demands[ROW_EXPORT_SHA256] = NULL;
            demands[ROW_CONFIRMATION] = ProofRunWords.NONE;
            demands[ROW_COUNTED] = ProofRunWords.NONE;
        }

        return [.. demands.Select(demand => new ProofPresenceData { Member = demand.Key, Demand = demand.Value })];
    }

    /// <summary>The members a certificate's settlement holds against what the contract demands of them.</summary>
    /// <param name="settlement">The settlement.</param>
    /// <param name="demands">The demands for its state (<see cref="Certificate"/>).</param>
    /// <returns>One sentence a member whose value the contract forbids; none when all hold.</returns>
    /// <exception cref="ArgumentNullException">There is no settlement or no list of demands.</exception>
    public static IReadOnlyList<string> Violations(ProofCertificateSettlementData settlement, IReadOnlyList<ProofPresenceData> demands)
    {
        ArgumentNullException.ThrowIfNull(settlement);
        ArgumentNullException.ThrowIfNull(demands);

        var held = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [STAGES_FULL] = settlement.FullState,
            [STAGES_FULL_OUTCOME] = settlement.FullOutcome,
            [STAGES_FAST] = settlement.FastState,
            [STAGES_FAST_OUTCOME] = settlement.FastOutcome,
            [STATEMENT_INTEGRITY] = settlement.StatementIntegrity,
            [AXIOM_INTEGRITY] = settlement.AxiomIntegrity,
            [KERNEL_VERIFICATION] = settlement.KernelVerification,
            [EXECUTION_INTEGRITY] = settlement.ExecutionIntegrity
        };

        return Compare(held, demands);
    }

    /// <summary>The members a <c>check</c> row's settlement holds against what the contract demands of them.</summary>
    /// <param name="row">The row's settled words.</param>
    /// <returns>One sentence a member whose value the contract forbids; none when all hold.</returns>
    /// <exception cref="ArgumentNullException">There is no row.</exception>
    public static IReadOnlyList<string> Violations(ProofRowSettlementData row)
    {
        ArgumentNullException.ThrowIfNull(row);

        var held = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [ROW_VERDICT] = row.Verdict,
            [ROW_EXECUTION] = row.Execution,
            [ROW_PATH] = row.Path,
            [ROW_HEARTBEATS] = row.HeartbeatsKept ? "kept" : null,
            [ROW_CONFIRMATION] = row.ConfirmationResult,
            [ROW_COUNTED] = row.Counted,
            [ROW_RECHECK] = row.RecheckResult,
            [ROW_EXPECTED_AGREEMENT] = row.ExpectedAgreement
        };

        return Compare(held, Row(row));
    }

    #endregion

    #region Tools

    private static void Full(Dictionary<string, string> demands, ProofCertificateStateData state)
    {
        if (state.Compare is null && state.Kernel is null)
            NotRun(demands, STAGES_FULL, STAGES_FULL_OUTCOME);

        // The pre-check's verdict is there when the copies settled it, accepted or refused; the
        // closure's declarations only when it was accepted. The compiled form's export settled its own
        // pre-check, and its statement check, with the copies that made it: they stand whatever the
        // full stage came to (a refusal of the check ended the run before it).
        var precheck = state.Precheck;
        if (!Accepted(precheck) && !Refused(precheck))
        {
            if (!(state.Form == ProofRunWords.COMPILED && Accepted(state.ExportCompiled)))
                demands[INPUTS_PRECHECK] = NULL;

            demands[INPUTS_VERIFIED] = NULL;
        }

        if (!Accepted(precheck))
            demands[STAGES_FULL_DECLARATIONS] = NULL;

        if (Refused(precheck))
        {
            // No program started after the refusal; a mismatch of the export's identity is never
            // a verified export.
            demands[ENDINGS] = NULL;
            demands[PEAKS] = NULL;
            if (precheck!.Refusal is ProofRunRefusals.EXPORT_SIZE_MISMATCH or ProofRunRefusals.EXPORT_DIGEST_MISMATCH)
                demands[INPUTS_VERIFIED] = NULL;
        }

        if (Failed(state.Kernel))
            demands[KERNEL_SECONDS] = NULL;

        if (!Answered(state.Compare) && !Answered(state.Kernel))
            demands[KERNEL_VERIFICATION] = ProofRunWords.NOT_CHECKED;
    }

    private static void NoCompare(Dictionary<string, string> demands, ProofStepData? compare, bool checkDecides)
    {
        demands[THEOREM_AXIOMS] = NULL;
        if (!checkDecides)
        {
            demands[AXIOMS_USED] = NULL;
            demands[AXIOMS_NATIVE] = NULL;
            demands[STATEMENT_INTEGRITY] = ProofRunWords.NOT_CHECKED;
            demands[AXIOM_INTEGRITY] = ProofRunWords.NOT_CHECKED;
        }

        demands[RECIPE] = NULL;
        demands[COMMANDS] = EMPTY;
        demands[MEASURED_SECONDS] = NULL;
        if (compare is null || Failed(compare))
            demands[COMPARE_SECONDS] = NULL;
    }

    private static void NotRun(Dictionary<string, string> demands, string stage, string outcome)
    {
        demands[stage] = ProofRunWords.NOT_RUN;
        demands[outcome] = NULL;
    }

    private static List<string> Compare(Dictionary<string, string?> held, IReadOnlyList<ProofPresenceData> demands)
    {
        var violations = new List<string>();
        foreach (var demand in demands)
        {
            if (!held.TryGetValue(demand.Member, out var value))
                continue;

            var holds = demand.Demand == NULL ? value is null : value == demand.Demand;
            if (!holds)
                violations.Add($"{demand.Member} is '{value ?? "null"}' where the contract asks for {demand.Demand}");
        }

        return violations;
    }

    #endregion
}
