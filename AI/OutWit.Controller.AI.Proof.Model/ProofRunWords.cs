namespace OutWit.Controller.AI.Proof.Model;

/// <summary>
/// The words of a run's documents that a node's result does not have: how complete an answer is
/// and why not, the certificate's dimensions, a <c>check</c> row's status, confirmation, re-check
/// and counting, how an answer was settled and how the platform bound it, the refusals a run and a
/// certificate state, the options and states of a run, and the alarms. A document names no
/// machine: these words say how many copies there were and how they compared, never where they
/// ran. The lists keep the order the documents' contract gives them.
/// </summary>
public static class ProofRunWords
{
    #region Constants

    /// <summary>Assurance: every required verification settled by two bound copies of one fan-out, or a resolved dispute, binding bound; a refused row: the refusal policy ran in full.</summary>
    public const string COMPLETE = "complete";

    /// <summary>Assurance: an answer short of the policy, its reasons listed.</summary>
    public const string PARTIAL = "partial";

    /// <summary>Assurance, row status, confirmation, re-check, execution integrity, alarm: copies disagreed and three more machines did not settle it.</summary>
    public const string DISPUTED = "disputed";

    /// <summary>Reason, and a dimension's word: only Lean's kernel accepted; the second kernel did not settle <c>accepted</c>.</summary>
    public const string ONE_KERNEL = "one_kernel";

    /// <summary>Reason: a required verification rests on one copy.</summary>
    public const string COPIES_SHORT = "copies_short";

    /// <summary>Reason and binding: the platform did not say which package a result came back for; no answer counts as a second machine.</summary>
    public const string UNBOUND = "unbound";

    /// <summary>Reason: the compiled form's fast stage only; no full replay ran.</summary>
    public const string FAST_ONLY = "fast_only";

    /// <summary>Reason: the full stage settled <c>accepted</c> and the requested fast stage did not complete.</summary>
    public const string FAST_INCOMPLETE = "fast_incomplete";

    /// <summary>Statement integrity: the project's theorems are the challenge's.</summary>
    public const string MATCHED = "matched";

    /// <summary>Statement integrity: a theorem is not the challenge's.</summary>
    public const string MISMATCH = "mismatch";

    /// <summary>A dimension that was not checked.</summary>
    public const string NOT_CHECKED = "not_checked";

    /// <summary>Statement integrity checked by the compiled form's check without kernels; and that check's word for itself.</summary>
    public const string STATEMENT_CHECK = "statement_check";

    /// <summary>The compiled form's statement check: the statements and the axioms are the challenge's and the policy's.</summary>
    public const string PASSED = "passed";

    /// <summary>Axiom integrity: only <c>propext</c>, <c>Classical.choice</c>, <c>Quot.sound</c>.</summary>
    public const string STANDARD = "standard";

    /// <summary>Axiom integrity: axioms beyond the standard three, each permitted and named.</summary>
    public const string EXTENDED = "extended";

    /// <summary>Axiom integrity, confirmation and a row's status: refused.</summary>
    public const string REFUSED = "refused";

    /// <summary>Kernel verification: both kernels accepted.</summary>
    public const string TWO_KERNELS = "two_kernels";

    /// <summary>Kernel verification: a kernel rejected the proof terms.</summary>
    public const string REJECTED = "rejected";

    /// <summary>Kernel verification's scope: the whole closure from the axioms (the full stage).</summary>
    public const string CLOSURE = "closure";

    /// <summary>Kernel verification's scope: the project's own modules on top of Mathlib's official build (the fast stage).</summary>
    public const string PROJECT = "project";

    /// <summary>Execution integrity: every required verification settled by two bound copies or a resolved dispute.</summary>
    public const string TWO_MACHINES = "two_machines";

    /// <summary>Execution integrity: an answer rests on one machine.</summary>
    public const string ONE_MACHINE = "one_machine";

    /// <summary>Execution integrity, binding, and every list's word of what is not there.</summary>
    public const string NONE = ProofResultWords.NONE;

    /// <summary>Source provenance: as the submitter declared it, never checked.</summary>
    public const string DECLARED = "declared";

    /// <summary>Challenge source: the job owner wrote it.</summary>
    public const string JOB_OWNER = "job_owner";

    /// <summary>Challenge source: the project's submitter wrote it.</summary>
    public const string SUBMITTER = "submitter";

    /// <summary>Challenge source: taken verbatim from a catalogue entry.</summary>
    public const string CATALOGUE = "catalogue";

    /// <summary>Row status: a settled answer.</summary>
    public const string OK = "ok";

    /// <summary>Row status: no node answered, after the repair round either.</summary>
    public const string NO_RESULT = "no_result";

    /// <summary>Confirmation: machines other than the checker judged the returned export against the challenge's export and accepted it.</summary>
    public const string CONFIRMED = "confirmed";

    /// <summary>Confirmation: no machine took it, or no answer came back.</summary>
    public const string UNAVAILABLE = ProofResultWords.UNAVAILABLE;

    /// <summary>Confirmation: left out by <c>confirm: sample</c>.</summary>
    public const string NOT_ASKED = "not_asked";

    /// <summary>Confirmation's scope: the returned export, not its making from the submitted text.</summary>
    public const string ARTIFACT = "artifact";

    /// <summary>Confirmation's scope (defined for a later policy): the candidate elaborated again and its export compared.</summary>
    public const string SOURCE = "source";

    /// <summary>Counted: an accepted row whose confirmation is <c>confirmed</c>.</summary>
    public const string VERIFIED = "verified";

    /// <summary>Counted: an accepted row whose confirmation is not <c>confirmed</c>.</summary>
    public const string UNVERIFIED = "unverified";

    /// <summary>Re-check and expected agreement: the answers agree.</summary>
    public const string AGREE = "agree";

    /// <summary>
    /// Re-check and expected agreement: the answers differ. Kernel verification: Lean's kernel, inside <c>compare</c>,
    /// rejected what nanoda accepted.
    /// </summary>
    public const string DISAGREE = "disagree";

    /// <summary>Expected: the dataset's label says the item is not accepted.</summary>
    public const string NOT_ACCEPTED = "not_accepted";

    /// <summary>Expected agreement: no settled mathematical verdict, or no label.</summary>
    public const string NOT_APPLICABLE = "n/a";

    /// <summary>Settled by: one copy, which nothing contradicted.</summary>
    public const string ONE_COPY = "one_copy";

    /// <summary>Settled by: copies that agreed.</summary>
    public const string COPIES = "copies";

    /// <summary>Settled by: the majority of three more copies; also the round of disputes.</summary>
    public const string DISPUTE = "dispute";

    /// <summary>Binding: every result was bound to the package it names (Grid 1.4.0 and later).</summary>
    public const string BOUND = "bound";

    /// <summary>Binding: some results were bound and some were not.</summary>
    public const string MIXED = "mixed";

    /// <summary>Stage state: the stage ran.</summary>
    public const string RUN = "run";

    /// <summary>Stage state: the stage never started.</summary>
    public const string NOT_RUN = "not_run";

    /// <summary>Stages: the full stage only.</summary>
    public const string FULL = "full";

    /// <summary>Stages: the fast stage only.</summary>
    public const string FAST = ProofResultWords.FAST;

    /// <summary>Stages: both stages.</summary>
    public const string BOTH = "both";

    /// <summary>Form: a Lean export.</summary>
    public const string EXPORT = "export";

    /// <summary>Form: compiled files.</summary>
    public const string COMPILED = "compiled";

    /// <summary>Confirm: every accepted item.</summary>
    public const string ALL = "all";

    /// <summary>Confirm: a share of the accepted items; why a row was re-checked: a sample chose it.</summary>
    public const string SAMPLE = "sample";

    /// <summary>Why a row was re-checked: it was accepted on one machine's word with an export that another row's settled answer has as well.</summary>
    public const string SHARED_EXPORT = "shared_export";

    /// <summary>Compression: zstd.</summary>
    public const string ZSTD = "zstd";

    /// <summary>Profile state at preflight: the run makes it on two machines.</summary>
    public const string TO_MAKE = "to_make";

    /// <summary>Profile state at preflight: the <c>check</c> profile, pinned in the controller.</summary>
    public const string PINNED = "pinned";

    /// <summary>Cap state at preflight: the figures are known; a dispute's outcome: a majority of three more copies settled it.</summary>
    public const string RESOLVED = "resolved";

    /// <summary>Cap state at preflight: it depends on an export that does not exist yet.</summary>
    public const string PENDING_ARTIFACTS = "pending_artifacts";

    /// <summary>Why the repeated-entry rule was left out: past the entries it covers.</summary>
    public const string ENTRIES_OVER_LIMIT = "entries_over_limit";

    /// <summary>Why the repeated-entry rule was left out: the export needed more of the rule's table than its stated size gave it.</summary>
    public const string TABLE_FULL = "table_full";

    /// <summary>Why the repeated-entry rule was left out: the table's looks cost more than its limit a key.</summary>
    public const string PROBE_LIMIT = "probe_limit";

    /// <summary>A dispute's cause: the copies' outcomes differ.</summary>
    public const string OUTCOMES_DIFFER = "outcomes_differ";

    /// <summary>A dispute's cause: the copies' pre-check verdict or counts differ.</summary>
    public const string PRECHECK_DIFFERS = "precheck_differs";

    /// <summary>A dispute's cause: the copies name other input or output digests.</summary>
    public const string DIGESTS_DIFFER = "digests_differ";

    /// <summary>A dispute's cause: the copies' outcomes are equal and their audited axiom sets differ.</summary>
    public const string AUDIT_DIFFERS = "audit_differs";

    /// <summary>A dispute's cause, and a result refused: more results than were asked for.</summary>
    public const string SURPLUS = "surplus";

    /// <summary>
    /// A dispute's cause: the row rests on the word of the machine that answered its package of the first fan-out, and
    /// a re-check found a lie among that machine's answers to the package.
    /// </summary>
    public const string LIE_IN_PACKAGE = "lie_in_package";

    /// <summary>A dispute's outcome: no answer was given by more copies than any other, and by two at least.</summary>
    public const string NO_MAJORITY = "no_majority";

    /// <summary>A dispute's outcome: fewer than two copies came back with an answer.</summary>
    public const string TOO_FEW_COPIES = "too_few_copies";

    /// <summary>A dispute's outcome: the leading answer does not lead by two machines once a machine's possible second answers are left out.</summary>
    public const string SURPLUS_COPIES = "surplus_copies";

    /// <summary>Round: the first send.</summary>
    public const string MAIN = "main";

    /// <summary>Round: a package short of its copies, sent again once.</summary>
    public const string REPAIR = "repair";

    /// <summary>Alarm: completed copies against the settled answer.</summary>
    public const string LIES = "lies";

    /// <summary>Alarm: two kernels disagree on an export that passed the pre-check.</summary>
    public const string KERNELS_DISAGREE = "kernels_disagree";

    /// <summary>Alarm: the stages settled opposite answers: the fast stage a rejection beside an accepted full stage, or an acceptance beside the full stage's rejection.</summary>
    public const string STAGES_DISAGREE = "stages_disagree";

    /// <summary>Alarm: two machines did not agree on a profile's manifest.</summary>
    public const string PROFILE_DISAGREE = "profile_disagree";

    /// <summary>Alarm: the copies of the challenge's export made different bytes, and three more did not settle it.</summary>
    public const string CHALLENGE_EXPORT_DISAGREE = "challenge_export_disagree";

    /// <summary>Alarm: a verification hit a cap or crashed on an export that passed the pre-check.</summary>
    public const string CAP_ON_PASSED_EXPORT = "cap_on_passed_export";

    /// <summary>Alarm: a required verification settled on fewer than two machines.</summary>
    public const string MACHINES_BELOW_TWO = "machines_below_two";

    /// <summary>Alarm: the binding is not <c>bound</c>.</summary>
    public const string NOT_BOUND = "not_bound";

    /// <summary>Alarm: a <c>check</c> row is <c>accepted</c> with a confirmation <c>refused</c>.</summary>
    public const string ACCEPTED_CONFIRMATION_REFUSED = "accepted_confirmation_refused";

    /// <summary>Alarm: the report does not count the rows or verifications it was written from.</summary>
    public const string COUNTS_MISMATCH = "counts_mismatch";

    /// <summary>
    /// An alarm of the compiled form: the statement check without a kernel and <c>compare</c> settled
    /// differently on one export, or the copies that made the same export differed on the check.
    /// </summary>
    public const string STATEMENT_CHECKS_DISAGREE = "statement_checks_disagree";

    /// <summary>Assurances.</summary>
    public static readonly IReadOnlyList<string> ASSURANCES = [COMPLETE, PARTIAL, DISPUTED];

    /// <summary>Why an assurance is partial.</summary>
    public static readonly IReadOnlyList<string> ASSURANCE_REASONS = [ONE_KERNEL, COPIES_SHORT, UNBOUND, FAST_ONLY, FAST_INCOMPLETE];

    /// <summary>Statement integrity.</summary>
    public static readonly IReadOnlyList<string> STATEMENT_INTEGRITIES = [MATCHED, MISMATCH, NOT_CHECKED];

    /// <summary>Which verification checked the statement.</summary>
    public static readonly IReadOnlyList<string> CHECKED_BY = [ProofResultWords.COMPARE, STATEMENT_CHECK];

    /// <summary>What the compiled form's statement check came to.</summary>
    public static readonly IReadOnlyList<string> STATEMENT_CHECK_OUTCOMES = [PASSED, ProofResultWords.STATEMENT_MISMATCH, ProofResultWords.AXIOMS_REFUSED];

    /// <summary>Axiom integrity.</summary>
    public static readonly IReadOnlyList<string> AXIOM_INTEGRITIES = [STANDARD, EXTENDED, REFUSED, NOT_CHECKED];

    /// <summary>Kernel verification.</summary>
    public static readonly IReadOnlyList<string> KERNEL_VERIFICATIONS = [TWO_KERNELS, ONE_KERNEL, REJECTED, DISAGREE, NOT_CHECKED];

    /// <summary>Kernel verification's scope.</summary>
    public static readonly IReadOnlyList<string> KERNEL_SCOPES = [CLOSURE, PROJECT];

    /// <summary>Execution integrity.</summary>
    public static readonly IReadOnlyList<string> EXECUTION_INTEGRITIES = [TWO_MACHINES, ONE_MACHINE, DISPUTED, NONE];

    /// <summary>Source provenance.</summary>
    public static readonly IReadOnlyList<string> SOURCE_PROVENANCES = [DECLARED];

    /// <summary>The challenge's source.</summary>
    public static readonly IReadOnlyList<string> CHALLENGE_SOURCES = [JOB_OWNER, SUBMITTER, CATALOGUE];

    /// <summary>A <c>check</c> row's status.</summary>
    public static readonly IReadOnlyList<string> STATUSES = [OK, REFUSED, NO_RESULT, DISPUTED];

    /// <summary>A confirmation's result.</summary>
    public static readonly IReadOnlyList<string> CONFIRMATIONS = [CONFIRMED, REFUSED, DISPUTED, UNAVAILABLE, NOT_ASKED, NONE];

    /// <summary>A refused confirmation's code.</summary>
    public static readonly IReadOnlyList<string> CONFIRMATION_CODES = [ProofResultWords.STATEMENT_MISMATCH, ProofResultWords.AXIOMS_REFUSED, ProofResultWords.KERNEL_REJECTED];

    /// <summary>What a confirmation judges.</summary>
    public static readonly IReadOnlyList<string> CONFIRMATION_SCOPES = [ARTIFACT, SOURCE];

    /// <summary>What a metric counts of a row.</summary>
    public static readonly IReadOnlyList<string> COUNTED = [VERIFIED, UNVERIFIED, NONE];

    /// <summary>A re-check's result.</summary>
    public static readonly IReadOnlyList<string> RECHECKS = [AGREE, DISAGREE, DISPUTED];

    /// <summary>Why a row was re-checked.</summary>
    public static readonly IReadOnlyList<string> RECHECK_REASONS = [SAMPLE, SHARED_EXPORT];

    /// <summary>An item's label.</summary>
    public static readonly IReadOnlyList<string> EXPECTED = [ProofResultWords.ACCEPTED, NOT_ACCEPTED, NONE];

    /// <summary>A row's verdict against its label.</summary>
    public static readonly IReadOnlyList<string> EXPECTED_AGREEMENTS = [AGREE, DISAGREE, NOT_APPLICABLE];

    /// <summary>How an answer was settled.</summary>
    public static readonly IReadOnlyList<string> SETTLED_BY = [ONE_COPY, COPIES, DISPUTE];

    /// <summary>The binding of a run's results.</summary>
    public static readonly IReadOnlyList<string> BINDINGS = [BOUND, UNBOUND, MIXED, NONE];

    /// <summary>The rounds of a run.</summary>
    public static readonly IReadOnlyList<string> ROUNDS = [MAIN, REPAIR, DISPUTE];

    /// <summary>A dispute's cause.</summary>
    public static readonly IReadOnlyList<string> DISPUTE_CAUSES = [OUTCOMES_DIFFER, PRECHECK_DIFFERS, DIGESTS_DIFFER, AUDIT_DIFFERS, SURPLUS, COPIES_SHORT, LIE_IN_PACKAGE];

    /// <summary>A dispute's outcome.</summary>
    public static readonly IReadOnlyList<string> DISPUTE_OUTCOMES = [RESOLVED, NO_MAJORITY, TOO_FEW_COPIES, SURPLUS_COPIES];

    /// <summary>The outcomes of a dispute that stands: no answer was settled.</summary>
    public static readonly IReadOnlyList<string> DISPUTES_STANDING = [NO_MAJORITY, TOO_FEW_COPIES, SURPLUS_COPIES];

    /// <summary>The alarms of a run.</summary>
    public static readonly IReadOnlyList<string> ALARMS =
    [
        LIES, DISPUTED, KERNELS_DISAGREE, STAGES_DISAGREE, PROFILE_DISAGREE, CHALLENGE_EXPORT_DISAGREE, CAP_ON_PASSED_EXPORT, MACHINES_BELOW_TWO, NOT_BOUND,
        ACCEPTED_CONFIRMATION_REFUSED, COUNTS_MISMATCH, STATEMENT_CHECKS_DISAGREE
    ];

    /// <summary>A stage's state.</summary>
    public static readonly IReadOnlyList<string> STAGE_STATES = [RUN, NOT_RUN];

    /// <summary>The option <c>stages</c>.</summary>
    public static readonly IReadOnlyList<string> STAGES = [FULL, FAST, BOTH];

    /// <summary>A manifest's form.</summary>
    public static readonly IReadOnlyList<string> FORMS = [EXPORT, COMPILED];

    /// <summary>The option <c>confirm</c>.</summary>
    public static readonly IReadOnlyList<string> CONFIRM = [ALL, SAMPLE];

    /// <summary>An export's compression.</summary>
    public static readonly IReadOnlyList<string> COMPRESSIONS = [ZSTD, NONE];

    /// <summary>A profile's state at preflight.</summary>
    public static readonly IReadOnlyList<string> PROFILE_STATES = [TO_MAKE, PINNED];

    /// <summary>A cap's state at preflight.</summary>
    public static readonly IReadOnlyList<string> CAP_STATES = [RESOLVED, PENDING_ARTIFACTS];

    /// <summary>Why the repeated-entry rule was left out.</summary>
    public static readonly IReadOnlyList<string> DUPLICATES_SKIPPED_REASONS = [ENTRIES_OVER_LIMIT, TABLE_FULL, PROBE_LIMIT];

    /// <summary>
    /// The pipeline's order: the steps of a <c>replay</c> in the order the run takes them, the
    /// pre-check standing for the one each copy of <c>compare</c> and <c>kernel</c> runs first. A
    /// certificate's execution is that of the earliest required step that did not complete.
    /// </summary>
    public static readonly IReadOnlyList<string> PIPELINE =
    [
        ProofResultWords.PROFILE, ProofResultWords.CHALLENGE_EXPORT, ProofResultWords.EXPORT_COMPILED, ProofResultWords.FAST, ProofRunRefusals.PRECHECK,
        ProofResultWords.COMPARE, ProofResultWords.KERNEL
    ];

    #endregion
}
