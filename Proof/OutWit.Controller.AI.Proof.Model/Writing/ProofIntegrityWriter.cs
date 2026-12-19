using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Settlement;
using static OutWit.Controller.AI.Proof.Model.Settlement.ProofSteps;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// Writes the integrity document of a run (<c>proof-integrity/1</c>, <c>docs/proof-integrity.schema.json</c>):
/// the copies asked and agreed, the disputes and how they ended, the lies, the copies that did not
/// complete (never lies), the repairs, the results refused, the nodes' faults, the binding, the
/// fan-outs, and the alarms. Counts and records by index or by verification, never a machine. What
/// the rows (a <c>check</c>, from the run's <see cref="ProofCheckTally"/>) or the settled steps (a
/// <c>replay</c>) say is taken from them; the run's ledger (<see cref="ProofIntegrityData"/>) gives the
/// rest. The alarms of a <c>replay</c> are its settlement's, with <c>lies</c> and
/// <c>counts_mismatch</c> beside them.
/// </summary>
public static class ProofIntegrityWriter
{
    #region Functions

    /// <summary>Writes the integrity document of a <c>check</c> run.</summary>
    /// <param name="stream">Where.</param>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="provenance">What the run ran with: the rows the set's reader read.</param>
    /// <param name="tally">The run's tally, as the results writer counted the rows.</param>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    public static void WriteCheck(Stream stream, ProofIntegrityData ledger, ProofProvenanceData provenance, ProofCheckTally tally)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(provenance);
        ArgumentNullException.ThrowIfNull(tally);

        var outcomes = tally.DisputeOutcomes;
        var summary = new Summary(
            tally.OneCopy,
            outcomes.Values.Sum(),
            outcomes.GetValueOrDefault(ProofRunWords.RESOLVED),
            tally.Statuses.GetValueOrDefault(ProofRunWords.DISPUTED),
            outcomes,
            tally.Statuses.GetValueOrDefault(ProofRunWords.NO_RESULT),
            tally.NoResultByCode,
            tally.Binding);

        var alarms = new HashSet<string>(StringComparer.Ordinal);
        Raise(alarms, ProofRunWords.LIES, ledger.Lies > 0);
        Raise(alarms, ProofRunWords.DISPUTED, tally.Disputes);
        Raise(alarms, ProofRunWords.CHALLENGE_EXPORT_DISAGREE, ledger.ChallengeExportsDisagree);
        Raise(alarms, ProofRunWords.MACHINES_BELOW_TWO, tally.MachinesBelowTwo);
        Raise(alarms, ProofRunWords.NOT_BOUND, tally.Binding != ProofRunWords.BOUND);
        Raise(alarms, ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED, tally.AcceptedConfirmationRefused);
        Raise(alarms, ProofRunWords.COUNTS_MISMATCH, tally.Rows != provenance.Rows);

        using var writer = new Utf8JsonWriter(stream, ProofJsonOut.OPTIONS);
        writer.WriteStartObject();
        writer.WriteString("schema", ProofDocumentWords.INTEGRITY);
        WriteSummary(writer, ledger, summary, "items_with_lies");
        writer.WriteNull("replay");
        WriteRecords(writer, ledger, alarms, check: true);
        writer.WriteEndObject();
    }

    /// <summary>Writes the integrity document of a <c>replay</c>.</summary>
    /// <param name="stream">Where.</param>
    /// <param name="ledger">The run's ledger.</param>
    /// <param name="state">The settled state of the certificate's steps.</param>
    /// <param name="copies">Every copy's result of the fast stage, <c>compare</c> and <c>kernel</c>, as the report lists them.</param>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    public static void WriteReplay(Stream stream, ProofIntegrityData ledger, ProofCertificateStateData state, IReadOnlyList<ProofVerificationResultData> copies)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(copies);

        var settlement = ProofCertificateSettlement.Settle(state);
        // The steps that settle on copies (the host's caps do not), and of them the verifications a
        // node runs as a package of its own (the pre-check runs inside compare and kernel, the
        // statement check inside the compiled form's export).
        var settling = Ran(state).Where(step => step.Step != ProofRunRefusals.CAPS).ToList();

        // The statement check's copies are compared whether or not the job needs its answer: their
        // dispute is counted, and one that stands is a person's to look at.
        if (StatementCheck(state) is { } check && !settling.Contains(check))
            settling.Add(check);

        var steps = settling.Where(step => step.Step is not (ProofRunRefusals.PRECHECK or ProofRunWords.STATEMENT_CHECK)).ToList();
        var outcomes = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var step in settling.Where(step => step.Dispute.Length > 0))
            outcomes[step.Dispute] = outcomes.GetValueOrDefault(step.Dispute) + 1;

        var summary = new Summary(
            settling.Count(step => Settled(step) && step.SettledBy == ProofRunWords.ONE_COPY),
            settling.Count(step => !string.IsNullOrEmpty(step.Dispute)),
            outcomes.GetValueOrDefault(ProofRunWords.RESOLVED),
            settling.Count(Standing),
            outcomes,
            0,
            new Dictionary<string, int>(),
            state.Binding);

        // A verification counts its copies as the copies listed for it: the report lists every one
        // that came back, so a step whose completed copies are not those listed is counted otherwise.
        var mismatch = steps.Where(step => step.Step is ProofResultWords.FAST or ProofResultWords.COMPARE or ProofResultWords.KERNEL)
            .Any(step => step.CopiesCompleted != copies.Count(copy => copy.Verification == step.Step && copy.Execution == ProofResultWords.COMPLETED));

        var alarms = new HashSet<string>(settlement.Alarms, StringComparer.Ordinal);
        Raise(alarms, ProofRunWords.LIES, ledger.Lies > 0);
        Raise(alarms, ProofRunWords.DISPUTED, summary.Disputed > 0);
        Raise(alarms, ProofRunWords.COUNTS_MISMATCH, mismatch);

        using var writer = new Utf8JsonWriter(stream, ProofJsonOut.OPTIONS);
        writer.WriteStartObject();
        writer.WriteString("schema", ProofDocumentWords.INTEGRITY);
        WriteSummary(writer, ledger, summary, "verifications_with_lies");

        writer.WriteStartObject("replay");
        writer.WriteNumber("precheck_disagreements", ledger.PrecheckDisagreements);
        var profile = state.ProfilePinned ? null : state.Profile;
        writer.WriteStartObject("profile");
        writer.WriteNumber("manifests_compared", profile?.CopiesCompleted ?? 0);
        writer.WriteNumber("manifests_agreed", profile?.MachinesAgreed ?? 0);
        writer.WriteEndObject();
        writer.WriteStartObject("challenge_export");
        writer.WriteNumber("copies", state.ChallengeExport?.CopiesCompleted ?? 0);
        writer.WriteNumber("agreed", state.ChallengeExport?.MachinesAgreed ?? 0);
        writer.WriteEndObject();
        writer.WriteBoolean("kernels_disagree", alarms.Contains(ProofRunWords.KERNELS_DISAGREE));
        writer.WriteStartArray("verifications");
        foreach (var step in steps)
        {
            writer.WriteStartObject();
            writer.WriteString("verification", step.Step);
            writer.WriteNumber("copies_asked", step.CopiesAsked);
            writer.WriteNumber("copies_completed", step.CopiesCompleted);
            writer.WriteNumber("machines_agreed", step.MachinesAgreed);
            writer.WriteString("settled_by", step.SettledBy);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();

        WriteRecords(writer, ledger, alarms, check: false);
        writer.WriteEndObject();
    }

    #endregion

    #region Tools

    private static void WriteSummary(Utf8JsonWriter writer, ProofIntegrityData ledger, Summary summary, string withLies)
    {
        var repairs = ProofJsonOut.Tally(ledger.RepairsByReason);
        var rejected = ProofJsonOut.Tally(ledger.Rejected);
        var faults = ProofJsonOut.Tally(ledger.NodeFaults);

        writer.WriteStartObject("summary");
        writer.WriteNumber("copies_made", ledger.CopiesMade);
        writer.WriteNumber("compared", ledger.Compared);
        writer.WriteNumber("agreements", ledger.Agreements);
        writer.WriteNumber("disagreements", ledger.Disagreements);
        writer.WriteNumber("one_copy", summary.OneCopy);
        writer.WriteNumber("disputes", summary.Disputes);
        writer.WriteNumber("disputes_resolved", summary.Resolved);
        writer.WriteNumber("disputed", summary.Disputed);
        ProofJsonOut.Counts(writer, "dispute_causes", ProofRunWords.DISPUTE_CAUSES, ledger.DisputeCauses);
        ProofJsonOut.Counts(writer, "dispute_outcomes", ProofRunWords.DISPUTE_OUTCOMES, summary.Outcomes);
        writer.WriteNumber("lies", ledger.Lies);
        writer.WriteNumber(withLies, ledger.WithLies);
        ProofJsonOut.Counts(writer, "execution_failures", ProofDocumentWords.FAILURES, ledger.ExecutionFailures);
        writer.WriteNumber("repairs", repairs.Values.Sum());
        ProofJsonOut.Counts(writer, "repairs_by_reason", ProofRunRefusals.NO_RESULT_CODES, repairs);
        writer.WriteNumber("no_result", summary.NoResult);
        ProofJsonOut.Counts(writer, "no_result_by_reason", ProofRunRefusals.NO_RESULT_CODES, summary.NoResultByCode);
        writer.WriteNumber("rejected_results", rejected.Values.Sum());
        ProofJsonOut.Counts(writer, "rejected", ProofRunRefusals.RESULTS_REFUSED, rejected);
        writer.WriteNumber("node_faults", faults.Values.Sum());
        ProofJsonOut.Counts(writer, "node_faults_by_code", ProofResultWords.NODE_FAULTS, faults);
        writer.WriteString("binding", summary.Binding);
        writer.WriteNumber("results_bound", ledger.ResultsBound);
        writer.WriteNumber("results_unbound", ledger.ResultsUnbound);
        writer.WriteEndObject();
    }

    private static void WriteRecords(Utf8JsonWriter writer, ProofIntegrityData ledger, HashSet<string> alarms, bool check)
    {
        writer.WriteStartArray("fan_outs");
        foreach (var fanOut in ledger.FanOuts)
        {
            writer.WriteStartObject();
            writer.WriteString("round", fanOut.Round);
            writer.WriteNumber("packages", fanOut.Packages);
            writer.WriteNumber("copies", fanOut.Copies);
            writer.WriteNumber("selected", fanOut.Selected);
            writer.WriteNumber("complete", fanOut.Complete);
            writer.WriteNumber("unanswered", fanOut.Unanswered);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();

        writer.WriteStartArray("disputes");
        foreach (var dispute in ledger.Disputes)
        {
            writer.WriteStartObject();
            if (check)
                writer.WriteNumber("index", dispute.Index);
            else
                writer.WriteString("verification", dispute.Verification);

            writer.WriteString("cause", dispute.Cause);
            writer.WriteString("outcome", dispute.Outcome);
            writer.WriteNumber("copies", dispute.Copies);
            if (check)
                writer.WriteString("before", dispute.Before);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        ProofJsonOut.Texts(writer, "alarms", ProofRunWords.ALARMS.Where(alarms.Contains));
    }

    private static void Raise(HashSet<string> alarms, string alarm, bool raised)
    {
        if (raised)
            alarms.Add(alarm);
    }

    #endregion

    #region Types

    /// <summary>What the summary takes from the rows or the settled steps.</summary>
    private sealed record Summary(int OneCopy, int Disputes, int Resolved, int Disputed, IReadOnlyDictionary<string, int> Outcomes, int NoResult,
        IReadOnlyDictionary<string, int> NoResultByCode, string Binding);

    #endregion
}
