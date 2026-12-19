using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// Writes the capabilities document (<c>proof-capabilities/1</c>, <c>docs/proof-capabilities.schema.json</c>):
/// everything a form needs without a run. The sentence on trusted machines, the profiles, the
/// kernels, the rule of the caps, what a node must report and the pool are the controller's
/// (<see cref="ProofCapabilitiesData"/>); the defaults and the ceilings of both options, the limits
/// of every input and every closed list of words the documents are written with are the model's
/// own, written from its constants, so a form and a run read the same numbers and words.
/// </summary>
public static class ProofCapabilitiesWriter
{
    #region Constants

    /// <summary>A class of cap a node can have free: the size of the demo kits.</summary>
    public const string KIT = "kit";

    /// <summary>A class of cap a node can have free: an export of the largest size taken.</summary>
    public const string LARGE = "large";

    /// <summary>The classes of cap the pool counts its nodes by.</summary>
    public static readonly IReadOnlyList<string> CAP_CLASSES = [KIT, LARGE];

    /// <summary>
    /// Every closed list of words the documents are written with, by the name the capabilities
    /// document gives it, in that document's order.
    /// </summary>
    public static readonly IReadOnlyList<(string Name, IReadOnlyList<string> Words)> WORDS =
    [
        ("outcomes", ProofResultWords.OUTCOMES),
        ("executions", ProofResultWords.EXECUTIONS),
        ("assurances", ProofRunWords.ASSURANCES),
        ("assurance_reasons", ProofRunWords.ASSURANCE_REASONS),
        ("statement_integrity", ProofRunWords.STATEMENT_INTEGRITIES),
        ("axiom_integrity", ProofRunWords.AXIOM_INTEGRITIES),
        ("kernel_verification", ProofRunWords.KERNEL_VERIFICATIONS),
        ("kernel_scopes", ProofRunWords.KERNEL_SCOPES),
        ("execution_integrity", ProofRunWords.EXECUTION_INTEGRITIES),
        ("source_provenance", ProofRunWords.SOURCE_PROVENANCES),
        ("challenge_sources", ProofRunWords.CHALLENGE_SOURCES),
        ("statuses", ProofRunWords.STATUSES),
        ("verdicts", ProofResultWords.VERDICTS),
        ("row_executions", ProofResultWords.ROW_EXECUTIONS),
        ("paths", ProofResultWords.PATHS),
        ("confirmations", ProofRunWords.CONFIRMATIONS),
        ("confirmation_codes", ProofRunWords.CONFIRMATION_CODES),
        ("confirmation_scopes", ProofRunWords.CONFIRMATION_SCOPES),
        ("counted", ProofRunWords.COUNTED),
        ("rechecks", ProofRunWords.RECHECKS),
        ("recheck_reasons", ProofRunWords.RECHECK_REASONS),
        ("expected", ProofRunWords.EXPECTED),
        ("expected_agreements", ProofRunWords.EXPECTED_AGREEMENTS),
        ("settled_by", ProofRunWords.SETTLED_BY),
        ("error_kinds", ProofResultWords.ERROR_KINDS),
        ("export_refused", ProofRunRefusals.PRECHECK_CODES),
        ("sanitizer_codes", ProofRunRefusals.SANITIZER_CODES),
        ("certificate_refusals", ProofRunRefusals.CERTIFICATE_CODES),
        ("refusal_places", ProofRunRefusals.PLACES),
        ("bindings", ProofRunWords.BINDINGS),
        ("dispute_causes", ProofRunWords.DISPUTE_CAUSES),
        ("dispute_outcomes", ProofRunWords.DISPUTE_OUTCOMES),
        ("results_refused", ProofRunRefusals.RESULTS_REFUSED),
        ("node_faults", ProofResultWords.NODE_FAULTS),
        ("no_result_codes", ProofRunRefusals.NO_RESULT_CODES),
        ("rounds", ProofRunWords.ROUNDS),
        ("verifications", ProofResultWords.VERIFICATIONS),
        ("pipeline", ProofRunWords.PIPELINE),
        ("sandboxes", ProofResultWords.SANDBOXES),
        ("stage_states", ProofRunWords.STAGE_STATES),
        ("stages", ProofRunWords.STAGES),
        ("forms", ProofRunWords.FORMS),
        ("confirm", ProofRunWords.CONFIRM),
        ("compressions", ProofRunWords.COMPRESSIONS),
        ("profile_states", ProofRunWords.PROFILE_STATES),
        ("cap_states", ProofRunWords.CAP_STATES),
        ("duplicates_skipped_reasons", ProofRunWords.DUPLICATES_SKIPPED_REASONS),
        ("alarms", ProofRunWords.ALARMS),
        ("degree_reasons", ProofResultWords.DEGREE_REASONS)
    ];

    #endregion

    #region Functions

    /// <summary>Writes the capabilities document.</summary>
    /// <param name="stream">Where.</param>
    /// <param name="capabilities">What the controller states.</param>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    /// <exception cref="ProofDocumentException">The pinned profile has no asset: nothing was written.</exception>
    public static void Write(Stream stream, ProofCapabilitiesData capabilities)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(capabilities);

        var profile = capabilities.Profile;
        if (profile.Asset is null)
            throw new ProofDocumentException(["profiles.check: the check profile has no asset"]);

        using var writer = new Utf8JsonWriter(stream, ProofJsonOut.OPTIONS);
        writer.WriteStartObject();
        writer.WriteString("schema", ProofDocumentWords.CAPABILITIES);
        writer.WriteString("controller", capabilities.Controller);
        writer.WriteString("model", capabilities.Model);
        writer.WriteString("trusted_machines", ProofSentences.TRUSTED_MACHINES);

        writer.WriteStartObject("profiles");
        writer.WriteStartObject("check");
        writer.WriteString("id", profile.Id);
        writer.WriteString("lean", profile.Lean.Version);
        writer.WriteString("mathlib", profile.Mathlib.Commit);
        writer.WriteString("asset_sha256", profile.Asset.Sha256);
        writer.WriteNumber("asset_bytes", profile.Asset.Bytes);
        writer.WriteEndObject();
        writer.WriteStartObject("replay");
        writer.WriteString("lean_min", ProofDocumentWords.LEAN_MIN);
        writer.WriteBoolean("made_on_demand", true);
        writer.WriteEndObject();
        writer.WriteEndObject();

        writer.WriteStartArray("kernels");
        foreach (var kernel in capabilities.Kernels)
        {
            writer.WriteStartObject();
            writer.WriteString("name", kernel.Name);
            writer.WriteString("version", kernel.Version);
            writer.WriteString("verification", kernel.Verification);
            writer.WriteNumber("threads", kernel.Threads);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();

        writer.WriteStartObject("defaults");
        ProofJsonOut.Options(writer, "check", new ProofCheckOptionsData());
        ProofJsonOut.Options(writer, "replay", new ProofReplayOptionsData());
        writer.WriteEndObject();
        WriteCeilings(writer);
        WriteLimits(writer);
        WriteCaps(writer, capabilities.Caps);

        writer.WriteStartObject("words");
        foreach (var (name, words) in WORDS)
            ProofJsonOut.Texts(writer, name, words);

        writer.WriteEndObject();

        writer.WriteStartObject("node");
        writer.WriteStartArray("activities");
        foreach (var need in capabilities.Nodes)
        {
            writer.WriteStartObject();
            writer.WriteString("activity", need.Activity);
            writer.WriteNumber("memory_bytes", need.MemoryBytes);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteString("priority", ProofDocumentWords.BELOW_NORMAL);
        writer.WriteEndObject();

        writer.WriteString("benchmark_unit", ProofDocumentWords.BENCHMARK_UNIT);
        ProofJsonOut.Texts(writer, "platforms", ProofDocumentWords.PLATFORMS);
        WritePool(writer, capabilities.Pool);
        writer.WriteEndObject();
    }

    #endregion

    #region Tools

    private static void WriteCeilings(Utf8JsonWriter writer)
    {
        writer.WriteStartObject("ceilings");
        writer.WriteStartObject("check");
        writer.WriteNumber("max_heartbeats", ProofCheckOptionsRules.MAX_HEARTBEATS);
        writer.WriteNumber("hard_cap_s", ProofCheckOptionsRules.MAX_HARD_CAP_SECONDS);
        writer.WriteNumber("permitted_axioms", ProofAxiomPolicyRules.MAX_AXIOMS);
        ProofJsonOut.Share(writer, "confirm_rate", ProofCheckOptionsRules.MAX_RATE);
        ProofJsonOut.Share(writer, "recheck_rate", ProofCheckOptionsRules.MAX_RATE);
        writer.WriteEndObject();
        writer.WriteStartObject("replay");
        writer.WriteNumber("permitted_axioms", ProofAxiomPolicyRules.MAX_AXIOMS);
        writer.WriteNumber("memory_cap_mb", ProofReplayOptionsRules.MAX_MEMORY_CAP_MB);
        writer.WriteNumber("wall_cap_min", ProofReplayOptionsRules.MAX_WALL_CAP_MINUTES);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteLimits(Utf8JsonWriter writer)
    {
        writer.WriteStartObject("limits");

        writer.WriteStartObject("items");
        writer.WriteNumber("rows", ProofInputLimits.ITEMS);
        writer.WriteNumber("set_bytes", ProofInputLimits.ITEM_SET_BYTES);
        writer.WriteNumber("line_bytes", ProofInputLimits.ITEM_LINE_BYTES);
        writer.WriteNumber("id_characters", ProofInputLimits.ID_CHARACTERS);
        writer.WriteNumber("challenge_bytes", ProofLangLimits.CHALLENGE_BYTES);
        writer.WriteNumber("solution_bytes", ProofLangLimits.SOLUTION_BYTES);
        writer.WriteNumber("open_entries", ProofInputLimits.OPEN_ENTRIES);
        writer.WriteNumber("open_bytes", ProofLangLimits.OPEN_BYTES);
        writer.WriteNumber("tags_characters", ProofInputLimits.TAGS_CHARACTERS);
        writer.WriteEndObject();

        writer.WriteStartObject("export");
        writer.WriteNumber("bytes", ProofExportLimits.EXPORT_BYTES);
        writer.WriteNumber("lines", ProofExportLimits.EXPORT_LINES);
        writer.WriteEndObject();

        writer.WriteStartObject("precheck");
        writer.WriteNumber("line_bytes", ProofExportLimits.LINE_BYTES);
        writer.WriteNumber("literal_digits", ProofExportLimits.LITERAL_DIGITS);
        writer.WriteNumber("term_depth", ProofExportLimits.TERM_DEPTH);
        writer.WriteNumber("json_depth", ProofExportLimits.JSON_DEPTH);
        writer.WriteNumber("duplicate_entries", ProofExportLimits.DUPLICATE_ENTRIES);
        writer.WriteEndObject();

        writer.WriteStartObject("compiled");
        writer.WriteNumber("modules", ProofInputLimits.COMPILED_MODULES);
        writer.WriteNumber("bytes", ProofInputLimits.COMPILED_BYTES);
        writer.WriteEndObject();

        writer.WriteStartObject("challenge");
        writer.WriteNumber("modules", ProofInputLimits.CHALLENGE_MODULES);
        writer.WriteNumber("module_bytes", ProofLangLimits.MODULE_BYTES);
        writer.WriteNumber("theorems", ProofExportLimits.THEOREMS);
        writer.WriteNumber("theorem_name_bytes", ProofExportLimits.THEOREM_NAME_BYTES);
        writer.WriteNumber("max_heartbeats", ProofInputLimits.CHALLENGE_HEARTBEATS_CEILING);
        writer.WriteNumber("thread_stack_kb", ProofInputLimits.THREAD_STACK_KB);
        ProofJsonOut.Texts(writer, "options", ProofInputLimits.CHALLENGE_OPTIONS);
        writer.WriteEndObject();

        writer.WriteEndObject();
    }

    private static void WriteCaps(Utf8JsonWriter writer, ProofCapsRuleData caps)
    {
        writer.WriteStartObject("caps");
        writer.WriteStartObject(ProofResultWords.COMPARE);
        writer.WriteNumber("floor_bytes", caps.CompareFloorBytes);
        writer.WriteNumber("bytes_per_gb", caps.CompareBytesPerGb);
        writer.WriteEndObject();
        writer.WriteStartObject(ProofResultWords.KERNEL);
        writer.WriteNumber("floor_bytes", caps.KernelFloorBytes);
        writer.WriteNumber("bytes_per_gb", caps.KernelBytesPerGb);
        writer.WriteEndObject();
        writer.WriteNumber("wall_base_s", caps.WallBaseSeconds);
        writer.WriteNumber("wall_per_gb_s", caps.WallPerGbSeconds);
        writer.WriteNumber("windows_free_commit_floor_bytes", caps.WindowsFreeCommitFloorBytes);
        writer.WriteEndObject();
    }

    private static void WritePool(Utf8JsonWriter writer, ProofPoolData? pool)
    {
        if (pool is null)
        {
            writer.WriteNull("pool");
            return;
        }

        writer.WriteStartObject("pool");
        writer.WriteNumber("nodes", pool.Nodes);
        writer.WriteStartObject("with_profile");
        foreach (var (id, count) in ProofJsonOut.Tally(pool.WithProfile).OrderBy(pair => pair.Key, StringComparer.Ordinal))
            writer.WriteNumber(id, count);

        writer.WriteEndObject();
        if (pool.WithCapFree is null)
            writer.WriteNull("with_cap_free");
        else
            ProofJsonOut.Counts(writer, "with_cap_free", CAP_CLASSES, pool.WithCapFree);

        writer.WriteEndObject();
    }

    #endregion
}
