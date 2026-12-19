using OutWit.Controller.Render.Model;

namespace OutWit.Controller.AI.Vision.Model;

/// <summary>
/// The words of a run's documents: a frame's status and the structural check it failed, how its labels
/// are vouched for (assurance), whether the sampling that was asked for happened, whether the platform
/// told the host which chunk each result answers (binding), the disputes' causes and outcomes, why a
/// result was refused (Smt's words, kept by name), why a chunk went out again, the fan-outs' rounds,
/// and the alarms of a run a person must look at. A document names no machine: these words say how
/// many copies there were and how they compared, never where they ran. Every list keeps the order the
/// documents give it.
/// </summary>
public static class VisionRunWords
{
    #region Constants

    /// <summary>Status: the frame is in the dataset.</summary>
    public const string OK = "ok";

    /// <summary>Status: a structural check failed (<see cref="STRUCTURAL_WORDS"/>); the frame is excluded. Honest copies fail it the same way: it is no lie.</summary>
    public const string STRUCTURAL = "structural";

    /// <summary>Status: the copies of the frame's chunk disagreed and three more did not settle it; the frame is excluded.</summary>
    public const string DISPUTED = "disputed";

    /// <summary>Status: no answer of the frame's chunk was taken, after the repair round either; the frame is excluded.</summary>
    public const string NO_RESULT = "no_result";

    /// <summary>A structural check of the host's: a non-zero <c>pass_index</c> the manifest's instances do not list.</summary>
    public const string INDEX_UNMAPPED = "index_unmapped";

    /// <summary>Assurance: two bound copies of the chunk, on two machines, with one label digest (or within the tolerance).</summary>
    public const string AGREED = "agreed";

    /// <summary>Assurance: the copies disagreed, and the majority of three more settled the chunk. Also a dispute's outcome.</summary>
    public const string RESOLVED = "resolved";

    /// <summary>Assurance: one machine's answer: the chunk was not sampled, or was sampled and left with one answer after the repair round.</summary>
    public const string ONE_COPY = "one_copy";

    /// <summary>
    /// Assurance: copies were compared, but the platform did not bind them to their chunk (a Grid older
    /// than 1.4.0), so the documents never count them as two machines. Also a binding.
    /// </summary>
    public const string UNBOUND = "unbound";

    /// <summary>Sampling: the run asked for no chunk to be rendered twice (the preview).</summary>
    public const string NONE = "none";

    /// <summary>Sampling: every chunk the rate asks for came back with two answers of one fan-out.</summary>
    public const string AS_ASKED = "as_asked";

    /// <summary>Sampling: fewer chunks than the rate asks for ended with two answers of one fan-out.</summary>
    public const string SHORT = "short";

    /// <summary>Binding: every result that came back was told to answer a chunk (Grid 1.4.0 and later).</summary>
    public const string BOUND = "bound";

    /// <summary>Binding: some results that came back were told and some were not; only the bound ones count as machines.</summary>
    public const string MIXED = "mixed";

    /// <summary>A dispute's cause: the copies' label digests differ, and not within the tolerance.</summary>
    public const string DIGESTS_DIFFER = "digests_differ";

    /// <summary>A dispute's cause, and a refusal: more answers to the chunk came back than were asked for.</summary>
    public const string SURPLUS = "surplus";

    /// <summary>A dispute's outcome: no digest was given by more copies than any other, and by two at least.</summary>
    public const string NO_MAJORITY = "no_majority";

    /// <summary>A dispute's outcome: fewer than two copies came back with an answer.</summary>
    public const string TOO_FEW_COPIES = "too_few_copies";

    /// <summary>A dispute's outcome: the leading digest does not lead by two machines once the answers that may be one machine's second are left out.</summary>
    public const string SURPLUS_COPIES = "surplus_copies";

    /// <summary>A refusal: a result under a ticket the fan-out did not give out.</summary>
    public const string UNKNOWN_TICKET = "unknown_ticket";

    /// <summary>A refusal: the same result returned again.</summary>
    public const string DUPLICATE = "duplicate";

    /// <summary>A refusal: a blob that does not download, is not the bytes its SHA-256 names, or is not a blob of the format at all.</summary>
    public const string UNREADABLE = "unreadable";

    /// <summary>A refusal: rows that are not exactly the chunk's frames, a row that breaks the format or its own mask, a claimed digest its rows do not give, or an archive that breaks the archive's format.</summary>
    public const string CONTENT = "content";

    /// <summary>A refusal: a result the platform told the host came back for a task of another chunk than the one it names.</summary>
    public const string OTHER_PACKAGE = "other_package";

    /// <summary>A repair's reason: nothing came back for the chunk.</summary>
    public const string NO_ANSWER = "no_answer";

    /// <summary>A repair's reason: only node faults came back for the chunk.</summary>
    public const string NODE_FAULT = "node_fault";

    /// <summary>A repair's reason: only refused results came back for the chunk.</summary>
    public const string REFUSED = "refused";

    /// <summary>A repair's reason: the chunk was sampled and came back with one answer.</summary>
    public const string COPIES_SHORT = "copies_short";

    /// <summary>A fan-out's round: the render.</summary>
    public const string MAIN = "main";

    /// <summary>A fan-out's round: the chunks without an answer, and the sampled ones short of two, once more to two machines.</summary>
    public const string REPAIR = "repair";

    /// <summary>
    /// A fan-out's round: when the first answers sent a chunk to a dispute (a lie the dispute round counts), every
    /// chunk that rests on one answer goes once more to two machines, so that a caught liar leaves no unchecked chunk.
    /// </summary>
    public const string RECHECK = "recheck";

    /// <summary>A fan-out's round: the chunks whose copies disagree, to three more machines.</summary>
    public const string DISPUTE = "dispute";

    /// <summary>An alarm: a lie was found (an accepted answer against the settled digest).</summary>
    public const string ALARM_LIES = "lies";

    /// <summary>An alarm: a dispute stands, and its frames are excluded.</summary>
    public const string ALARM_DISPUTED = "disputed";

    /// <summary>An alarm: the run asked for copies and its binding is not <c>bound</c>.</summary>
    public const string ALARM_NOT_BOUND = "not_bound";

    /// <summary>An alarm: the sampling that was asked for did not happen in full.</summary>
    public const string ALARM_SAMPLING_SHORT = "sampling_short";

    /// <summary>An alarm: more than 0.5 % of the frames failed a structural check (a rig that breaks within its range).</summary>
    public const string ALARM_STRUCTURAL = "structural_over_limit";

    /// <summary>An alarm: a category of the manifest is in no frame of the dataset.</summary>
    public const string ALARM_CATEGORY_ABSENT = "category_absent";

    /// <summary>An alarm: a category of the manifest is in fewer than 1 % of the dataset's frames.</summary>
    public const string ALARM_CATEGORY_RARE = "category_rare";

    /// <summary>An alarm: the results carried more than one Blender version.</summary>
    public const string ALARM_BLENDER_VERSIONS = "blender_versions";

    /// <summary>An alarm: the frames the report counts are not the frames of the run's range.</summary>
    public const string ALARM_COUNT_MISMATCH = "count_mismatch";

    /// <summary>The share of the frames above which structural failures are an alarm: 0.5 %.</summary>
    public const double STRUCTURAL_ALARM_SHARE = 0.005;

    /// <summary>The share of the dataset's frames under which a category is rare: 1 %.</summary>
    public const double RARE_CATEGORY_SHARE = 0.01;

    /// <summary>Every status of a frame, in the order the documents list them.</summary>
    public static readonly IReadOnlyList<string> STATUSES = [OK, STRUCTURAL, DISPUTED, NO_RESULT];

    /// <summary>Every structural check a frame can fail: Render's row statuses but <c>ok</c>, with the host's <see cref="INDEX_UNMAPPED"/> after the index checks.</summary>
    public static readonly IReadOnlyList<string> STRUCTURAL_WORDS =
    [
        RenderAnnotationStatus.SIZE_MISMATCH, RenderAnnotationStatus.INDEX_NOT_INTEGRAL, RenderAnnotationStatus.INDEX_OUT_OF_RANGE, INDEX_UNMAPPED,
        RenderAnnotationStatus.IMAGE_INVALID, RenderAnnotationStatus.LABELS_TOO_LARGE
    ];

    /// <summary>Every assurance of a frame's labels.</summary>
    public static readonly IReadOnlyList<string> ASSURANCES = [AGREED, RESOLVED, ONE_COPY, UNBOUND];

    /// <summary>Every state of a run's sampling.</summary>
    public static readonly IReadOnlyList<string> SAMPLINGS = [NONE, AS_ASKED, SHORT];

    /// <summary>Every binding of a run: whether the platform told the host which chunk each result answers.</summary>
    public static readonly IReadOnlyList<string> BINDINGS = [BOUND, UNBOUND, MIXED, NONE];

    /// <summary>Every cause of a dispute.</summary>
    public static readonly IReadOnlyList<string> DISPUTE_CAUSES = [DIGESTS_DIFFER, SURPLUS];

    /// <summary>Every outcome of a dispute.</summary>
    public static readonly IReadOnlyList<string> DISPUTE_OUTCOMES = [RESOLVED, NO_MAJORITY, TOO_FEW_COPIES, SURPLUS_COPIES];

    /// <summary>Every outcome of a dispute that stands: its chunk's frames are disputed.</summary>
    public static readonly IReadOnlyList<string> DISPUTES_STANDING = [NO_MAJORITY, TOO_FEW_COPIES, SURPLUS_COPIES];

    /// <summary>Every reason a result is refused (Smt's words): a refused result is no answer, never a lie.</summary>
    public static readonly IReadOnlyList<string> REJECTED = [UNKNOWN_TICKET, DUPLICATE, UNREADABLE, CONTENT, SURPLUS, OTHER_PACKAGE];

    /// <summary>Every reason a chunk goes out again in the repair round.</summary>
    public static readonly IReadOnlyList<string> REPAIR_REASONS = [NO_ANSWER, NODE_FAULT, REFUSED, COPIES_SHORT];

    /// <summary>Every round of a fan-out, in the order a run sends them.</summary>
    public static readonly IReadOnlyList<string> ROUNDS = [MAIN, REPAIR, RECHECK, DISPUTE];

    /// <summary>
    /// Every reason the recheck round runs: the cause of the disputes the first answers sent, <c>digests_differ</c>
    /// before <c>surplus</c> when there are both.
    /// </summary>
    public static readonly IReadOnlyList<string> RECHECK_REASONS = [DIGESTS_DIFFER, SURPLUS];

    /// <summary>Every alarm, in the order the report lists them.</summary>
    public static readonly IReadOnlyList<string> ALARMS =
    [
        ALARM_LIES, ALARM_DISPUTED, ALARM_NOT_BOUND, ALARM_SAMPLING_SHORT, ALARM_STRUCTURAL, ALARM_CATEGORY_ABSENT, ALARM_CATEGORY_RARE,
        ALARM_BLENDER_VERSIONS, ALARM_COUNT_MISMATCH
    ];

    #endregion
}
