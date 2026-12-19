using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Model.Lang;

namespace OutWit.Controller.AI.Proof.Tests.Words;

/// <summary>
/// Every closed list of words of the documents, word by word in the order the documents' contract
/// gives it. The contract is not in the repository, so each list is written out here: a word
/// added, removed, renamed or moved shows in review as a change of this file.
/// </summary>
[TestFixture]
public sealed class ProofWordsTests
{
    #region Sources

    private static IEnumerable<TestCaseData> Lists()
    {
        yield return List("outcomes", ProofResultWords.OUTCOMES, "accepted", "kernel_rejected", "statement_mismatch", "axioms_refused", "undetermined");
        yield return List("executions", ProofResultWords.EXECUTIONS, "completed", "unsupported", "timeout", "memory_cap", "crashed", "cancelled", "unavailable");
        yield return List("assurances", ProofRunWords.ASSURANCES, "complete", "partial", "disputed");
        yield return List("assurance_reasons", ProofRunWords.ASSURANCE_REASONS, "one_kernel", "copies_short", "unbound", "fast_only", "fast_incomplete");
        yield return List("statement_integrity", ProofRunWords.STATEMENT_INTEGRITIES, "matched", "mismatch", "not_checked");
        yield return List("checked_by", ProofRunWords.CHECKED_BY, "compare", "statement_check");
        yield return List("statement_check_outcome", ProofRunWords.STATEMENT_CHECK_OUTCOMES, "passed", "statement_mismatch", "axioms_refused");
        yield return List("axiom_integrity", ProofRunWords.AXIOM_INTEGRITIES, "standard", "extended", "refused", "not_checked");
        yield return List("kernel_verification", ProofRunWords.KERNEL_VERIFICATIONS, "two_kernels", "one_kernel", "rejected", "disagree", "not_checked");
        yield return List("kernel_scope", ProofRunWords.KERNEL_SCOPES, "closure", "project");
        yield return List("execution_integrity", ProofRunWords.EXECUTION_INTEGRITIES, "two_machines", "one_machine", "disputed", "none");
        yield return List("source_provenance", ProofRunWords.SOURCE_PROVENANCES, "declared");
        yield return List("challenge_sources", ProofRunWords.CHALLENGE_SOURCES, "job_owner", "submitter", "catalogue");
        yield return List("row_status", ProofRunWords.STATUSES, "ok", "refused", "no_result", "disputed");
        yield return List("row_verdict", ProofResultWords.VERDICTS, "accepted", "rejected", "incomplete", "axioms_refused", "statement_mismatch", "challenge_error", "budget", "undetermined", "none");
        yield return List("row_execution", ProofResultWords.ROW_EXECUTIONS, "completed", "timeout", "memory_cap", "crashed", "cancelled", "none");
        yield return List("row_path", ProofResultWords.PATHS, "pool", "fresh", "none");
        yield return List("confirmation_result", ProofRunWords.CONFIRMATIONS, "confirmed", "refused", "disputed", "unavailable", "not_asked", "none");
        yield return List("confirmation_code", ProofRunWords.CONFIRMATION_CODES, "statement_mismatch", "axioms_refused", "kernel_rejected");
        yield return List("confirmation_scope", ProofRunWords.CONFIRMATION_SCOPES, "artifact", "source");
        yield return List("counted", ProofRunWords.COUNTED, "verified", "unverified", "none");
        yield return List("recheck_result", ProofRunWords.RECHECKS, "agree", "disagree", "disputed");
        yield return List("recheck_reason", ProofRunWords.RECHECK_REASONS, "sample", "shared_export");
        yield return List("expected", ProofRunWords.EXPECTED, "accepted", "not_accepted", "none");
        yield return List("expected_agreement", ProofRunWords.EXPECTED_AGREEMENTS, "agree", "disagree", "n/a");
        yield return List("settled_by", ProofRunWords.SETTLED_BY, "one_copy", "copies", "dispute");
        yield return List("error_kind", ProofResultWords.ERROR_KINDS, "unknown_identifier", "type_mismatch", "unsolved_goals", "tactic_failed", "syntax", "other");
        yield return List("precheck_codes", ProofRunRefusals.PRECHECK_CODES, "meta_invalid", "index_invalid", "entry_duplicate", "line_too_long", "literal_too_long", "term_too_deep",
            "json_invalid", "theorem_missing", "too_large", "compression_invalid");
        yield return List("sanitizer_codes", ProofRunRefusals.SANITIZER_CODES, "row_malformed", "row_too_long", "id_invalid", "id_duplicate", "field_missing", "field_invalid",
            "field_not_allowed", "text_too_long", "character_not_allowed", "syntax_error", "command_not_allowed", "attribute_not_allowed", "option_not_allowed", "declaration_count",
            "name_mismatch", "challenge_invalid", "too_many_items", "set_too_large");
        yield return List("certificate_refusals", ProofRunRefusals.CERTIFICATE_CODES, "export_size_mismatch", "export_digest_mismatch", "cap_over_ceiling", "profile_unavailable",
            "challenge_error", "challenge_mismatch", "compiled_invalid", "load_error");
        yield return List("refusal_where", ProofRunRefusals.PLACES, "precheck", "caps", "profile", "challenge", "files");
        yield return List("binding", ProofRunWords.BINDINGS, "bound", "unbound", "mixed", "none");
        yield return List("dispute_causes", ProofRunWords.DISPUTE_CAUSES, "outcomes_differ", "precheck_differs", "digests_differ", "audit_differs", "surplus", "copies_short", "lie_in_package");
        yield return List("dispute_outcomes", ProofRunWords.DISPUTE_OUTCOMES, "resolved", "no_majority", "too_few_copies", "surplus_copies");
        yield return List("results_refused", ProofRunRefusals.RESULTS_REFUSED, "unknown_ticket", "duplicate", "unreadable", "content", "surplus", "other_package");
        yield return List("node_faults", ProofResultWords.NODE_FAULTS, "version_mismatch", "package_invalid", "ticket_invalid", "package_too_large", "package_hash_mismatch",
            "package_unreadable", "package_mismatch", "memory_insufficient", "disk_insufficient", "toolchain_unavailable", "profile_unavailable", "download_failed", "upload_failed");
        yield return List("no_result_codes", ProofRunRefusals.NO_RESULT_CODES, "version_mismatch", "package_invalid", "ticket_invalid", "package_too_large", "package_hash_mismatch",
            "package_unreadable", "package_mismatch", "memory_insufficient", "disk_insufficient", "toolchain_unavailable", "profile_unavailable", "download_failed", "upload_failed",
            "node_refused", "cancelled", "host_fault", "unknown_ticket", "duplicate", "unreadable", "content", "surplus", "other_package", "no_answer");
        yield return List("rounds", ProofRunWords.ROUNDS, "main", "repair", "dispute");
        yield return List("verification", ProofResultWords.VERIFICATIONS, "check", "confirm", "recheck", "challenge_export", "profile", "export_compiled", "fast", "compare", "kernel");
        yield return List("pipeline", ProofRunWords.PIPELINE, "profile", "challenge_export", "export_compiled", "fast", "precheck", "compare", "kernel");
        yield return List("sandbox", ProofResultWords.SANDBOXES, "bwrap", "none");
        yield return List("stage_state", ProofRunWords.STAGE_STATES, "run", "not_run");
        yield return List("stages", ProofRunWords.STAGES, "full", "fast", "both");
        yield return List("form", ProofRunWords.FORMS, "export", "compiled");
        yield return List("confirm", ProofRunWords.CONFIRM, "all", "sample");
        yield return List("compression", ProofRunWords.COMPRESSIONS, "zstd", "none");
        yield return List("profile_state", ProofRunWords.PROFILE_STATES, "to_make", "pinned");
        yield return List("cap_state", ProofRunWords.CAP_STATES, "resolved", "pending_artifacts");
        yield return List("duplicates_skipped_reason", ProofRunWords.DUPLICATES_SKIPPED_REASONS, "entries_over_limit", "table_full", "probe_limit");
        yield return List("alarms", ProofRunWords.ALARMS, "lies", "disputed", "kernels_disagree", "stages_disagree", "profile_disagree", "challenge_export_disagree",
            "cap_on_passed_export", "machines_below_two", "not_bound", "accepted_confirmation_refused", "counts_mismatch",
            "statement_checks_disagree");
        yield return List("degree_reason", ProofResultWords.DEGREE_REASONS, "cores", "cap", "memory", "commit", "no_memory");
    }

    #endregion

    #region List Tests

    [TestCaseSource(nameof(Lists))]
    public void AListIsTheContractsWordByWordTest(IReadOnlyList<string> list, string[] words)
    {
        Assert.Multiple(() =>
        {
            Assert.That(list, Is.EqualTo(words), "the words and their order");
            Assert.That(list, Is.Unique, "no word twice");
            Assert.That(list, Has.All.Matches<string>(word => word == "n/a" || word.All(character => character is >= 'a' and <= 'z' or '_')), "lower case and underscores");
        });
    }

    [Test]
    public void EveryPublicListIsHeldByATestTest()
    {
        // A list the documents write that no case above names would change without a word in review.
        var held = Lists().Select(data => data.Arguments[0]).ToHashSet(ReferenceEqualityComparer.Instance);
        var lists = new[] { typeof(ProofResultWords), typeof(ProofRunWords), typeof(ProofRunRefusals) }
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(field => field.FieldType == typeof(IReadOnlyList<string>))
            .ToList();

        var exempt = new[] { nameof(ProofRunWords.DISPUTES_STANDING) };
        Assert.That(lists.Where(field => !exempt.Contains(field.Name) && !held.Contains(field.GetValue(null)!)).Select(field => $"{field.DeclaringType!.Name}.{field.Name}"), Is.Empty);
    }

    #endregion

    #region Relation Tests

    [Test]
    public void TheCodesOfOtherPlacesAreTheSameWordsTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofRunRefusals.PRECHECK_CODES, Is.EquivalentTo(ProofExportCodes.All), "the pre-check's codes are the reader's");
            Assert.That(ProofRefusalCodes.All, Is.SubsetOf(ProofRunRefusals.SANITIZER_CODES), "the codes of a text are among the sanitizer's");
            Assert.That(ProofRunWords.DISPUTES_STANDING, Is.EqualTo(ProofRunWords.DISPUTE_OUTCOMES.Skip(1)), "every outcome of a dispute but resolved leaves it standing");
        });
    }

    [Test]
    public void EveryRefusalOfACertificateHasItsPlaceTest()
    {
        Assert.Multiple(() =>
        {
            foreach (var code in ProofRunRefusals.PRECHECK_CODES)
                Assert.That(ProofRunRefusals.PlaceOf(code), Is.EqualTo("precheck"), code);

            Assert.That(ProofRunRefusals.CERTIFICATE_CODES.Select(ProofRunRefusals.PlaceOf),
                Is.EqualTo(new[] { "precheck", "precheck", "caps", "profile", "challenge", "challenge", "files", "files" }));
            Assert.That(ProofRunRefusals.PlaceOf("syntax_error"), Is.Empty, "a code a certificate does not state has no place");
            Assert.That(ProofRunRefusals.PlaceOf(""), Is.Empty);
        });
    }

    [Test]
    public void TheOptionsWordsAreTheEnumsNamesTest()
    {
        var options = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };

        Assert.Multiple(() =>
        {
            Assert.That(Words<ProofConfirm>(), Is.EqualTo(ProofRunWords.CONFIRM));
            Assert.That(Words<ProofStages>(), Is.EqualTo(ProofRunWords.STAGES));
            Assert.That(Words<ProofForm>(), Is.EqualTo(ProofRunWords.FORMS));
            Assert.That(Words<ProofProfileState>(), Is.EqualTo(ProofRunWords.PROFILE_STATES));
            Assert.That(Words<ProofCapState>(), Is.EqualTo(ProofRunWords.CAP_STATES.Reverse()), "a new cap is the one without figures");
            Assert.That(Words<ProofCapVerification>(), Is.EquivalentTo(ProofRunWords.PIPELINE.Where(ProofResultWords.VERIFICATIONS.Contains)), "every verification of a replay's pipeline has a cap");
            Assert.That(default(ProofConfirm), Is.EqualTo(ProofConfirm.All), "a new option holds the default");
            Assert.That(default(ProofStages), Is.EqualTo(ProofStages.Full), "a new option holds the default");
            Assert.That(new ProofCapData().State, Is.EqualTo(ProofCapState.PendingArtifacts), "a cap without figures is not a resolved one");
        });
        return;

        IEnumerable<string> Words<T>() where T : struct, Enum => Enum.GetValues<T>().Select(value => JsonSerializer.Serialize(value, options).Trim('"'));
    }

    [Test]
    public void TheStandardAxiomsAreTheThreeTest()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ProofAxioms.STANDARD, Is.EqualTo(new[] { "propext", "Classical.choice", "Quot.sound" }));
            Assert.That(ProofAxioms.AreStandard(["Quot.sound", "propext"]), Is.True);
            Assert.That(ProofAxioms.AreStandard([]), Is.True);
            Assert.That(ProofAxioms.AreStandard(["propext", "Lean.ofReduceBool"]), Is.False);
            Assert.That(ProofAxioms.AreStandard(["sorryAx"]), Is.False);
            Assert.That(ProofAxioms.Canonical(["propext", "Quot.sound", "Classical.choice", "propext"]), Is.EqualTo(new[] { "Classical.choice", "Quot.sound", "propext" }));
        });
    }

    #endregion

    #region Tools

    private static TestCaseData List(string name, IReadOnlyList<string> list, params string[] words)
    {
        return new TestCaseData(list, words).SetName($"{{m}}({name})");
    }

    #endregion
}
