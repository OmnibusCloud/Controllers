using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// Writes the report of a run (<c>proof-report/1</c>, <c>docs/proof-report.schema.json</c>): what it
/// ran with in short, and for a <c>check</c> run the rows counted by every word (from the run's
/// <see cref="ProofCheckTally"/>, which counted the rows as the results were written), the re-check's
/// sample and the seed it was drawn with, the axiom sets, the heartbeats a path, the flips, the agreement
/// with the labels and the bytes the run moved; for a
/// <c>replay</c> the certificate's three outcomes, each copy of each verification numbered from 1 in
/// the order the results came (never a machine, never its platform), and the pre-check's counts. The
/// options are written as the run resolved them; a count by word names every word of its list.
/// </summary>
public static class ProofReportWriter
{
    #region Constants

    private const double MEDIAN = 0.5;
    private const double P90 = 0.9;

    #endregion

    #region Functions

    /// <summary>Writes the report of a <c>check</c> run.</summary>
    /// <param name="stream">Where.</param>
    /// <param name="provenance">What the run ran with: the versions and the set's bytes read.</param>
    /// <param name="options">The run's options.</param>
    /// <param name="run">The seed of its samples and the bytes it moved.</param>
    /// <param name="tally">The run's tally, as the results writer counted the rows.</param>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    /// <exception cref="ProofDocumentException">The seed is none: nothing was written.</exception>
    public static void WriteCheck(Stream stream, ProofProvenanceData provenance, ProofCheckOptionsData options, ProofCheckRunData run, ProofCheckTally tally)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(provenance);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(tally);

        if (!ProofSample.IsSeed(run.SampleSeed))
            throw new ProofDocumentException(["check.sample_seed is not 64 lower-case hexadecimal digits"]);

        var resolved = ProofCheckOptionsRules.Resolve(options);
        using var writer = new Utf8JsonWriter(stream, ProofJsonOut.OPTIONS);
        writer.WriteStartObject();
        writer.WriteString("schema", ProofDocumentWords.REPORT);

        writer.WriteStartObject("run");
        writer.WriteString("mode", ProofDocumentWords.CHECK);
        writer.WriteString("controller", provenance.Controller);
        writer.WriteString("model", provenance.Model);
        writer.WriteString("profile", resolved.Profile);
        ProofJsonOut.Options(writer, "options", options);
        writer.WriteString("binding", tally.Binding);
        writer.WriteStartObject("confirm");
        writer.WriteString("mode", ProofJsonOut.Confirm(resolved.Confirm));
        writer.WriteBoolean("fully_confirmed", tally.FullyConfirmed);
        writer.WriteEndObject();
        writer.WriteEndObject();

        WriteCheckCounts(writer, provenance, resolved, run, tally);
        writer.WriteNull("replay");

        var messages = new List<string> { ProofSentences.CONFIRMATION_SCOPE };
        if (tally.NativeAccepted)
            messages.Add(ProofSentences.NATIVE_ROWS);

        if (tally.Binding != ProofRunWords.BOUND)
            messages.Add(ProofSentences.UNBOUND);

        ProofJsonOut.Texts(writer, "messages", messages);
        writer.WriteEndObject();
    }

    /// <summary>Writes the report of a <c>replay</c>.</summary>
    /// <param name="stream">Where.</param>
    /// <param name="provenance">What the run ran with: the versions.</param>
    /// <param name="options">The run's options.</param>
    /// <param name="certificate">The run's certificate, as it was written.</param>
    /// <param name="copies">Every copy's result of the fast stage, <c>compare</c> and <c>kernel</c>, in the order the results came.</param>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    public static void WriteReplay(Stream stream, ProofProvenanceData provenance, ProofReplayOptionsData options, ProofCertificateData certificate,
        IReadOnlyList<ProofVerificationResultData> copies)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(provenance);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(copies);

        using var writer = new Utf8JsonWriter(stream, ProofJsonOut.OPTIONS);
        writer.WriteStartObject();
        writer.WriteString("schema", ProofDocumentWords.REPORT);

        writer.WriteStartObject("run");
        writer.WriteString("mode", ProofDocumentWords.REPLAY);
        writer.WriteString("controller", provenance.Controller);
        writer.WriteString("model", provenance.Model);
        ProofJsonOut.Text(writer, "profile", certificate.Versions.Profile?.Id);
        ProofJsonOut.Options(writer, "options", options);
        writer.WriteString("binding", certificate.Dimensions.ExecutionIntegrity.Binding);
        writer.WriteNull("confirm");
        writer.WriteEndObject();

        writer.WriteNull("check");

        writer.WriteStartObject("replay");
        writer.WriteString("outcome", certificate.Outcome);
        writer.WriteString("execution", certificate.Execution);
        writer.WriteString("assurance", certificate.Assurance);
        writer.WriteStartObject("stages");

        writer.WriteStartObject("fast");
        writer.WriteString("state", certificate.Stages.Fast.State);
        if (certificate.Stages.Fast.State == ProofRunWords.RUN)
            WriteCopies(writer, copies, ProofResultWords.FAST);

        writer.WriteEndObject();

        writer.WriteStartObject("full");
        writer.WriteString("state", certificate.Stages.Full.State);
        if (certificate.Stages.Full.State == ProofRunWords.RUN)
        {
            writer.WriteStartArray("verifications");
            foreach (var verification in certificate.Stages.Full.Verifications)
            {
                writer.WriteStartObject();
                writer.WriteString("verification", verification.Verification);
                WriteCopies(writer, copies, verification.Verification);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
        ProofJsonOut.Precheck(writer, "precheck", certificate.Inputs.Export?.Precheck);
        writer.WriteEndObject();

        ProofJsonOut.Texts(writer, "messages", certificate.Messages);
        writer.WriteEndObject();
    }

    /// <summary>A share of a list of whole numbers by the nearest rank: the value at the rank <c>ceil(share * count)</c> of the sorted list.</summary>
    /// <param name="sorted">The values, sorted from the least.</param>
    /// <param name="share">The share, above 0 and at most 1.</param>
    /// <returns>The value; null for an empty list.</returns>
    public static long? NearestRank(IReadOnlyList<long> sorted, double share)
    {
        ArgumentNullException.ThrowIfNull(sorted);

        if (sorted.Count == 0)
            return null;

        var rank = (int)Math.Ceiling(share * sorted.Count);
        return sorted[Math.Clamp(rank, 1, sorted.Count) - 1];
    }

    #endregion

    #region Tools

    private static void WriteCheckCounts(Utf8JsonWriter writer, ProofProvenanceData provenance, ProofCheckOptionsData resolved, ProofCheckRunData run, ProofCheckTally tally)
    {
        writer.WriteStartObject("check");

        writer.WriteStartObject("items");
        writer.WriteNumber("rows", tally.Rows);
        writer.WriteNumber("accepted", tally.Taken);
        writer.WriteNumber("refused", tally.Refused);
        ProofJsonOut.Counts(writer, "refused_by_code", ProofRunRefusals.SANITIZER_CODES, tally.RefusedByCode);
        writer.WriteEndObject();

        writer.WriteBoolean("truncated", tally.Truncated);
        writer.WriteNumber("bytes_read", provenance.BytesRead);
        ProofJsonOut.Counts(writer, "statuses", ProofRunWords.STATUSES, tally.Statuses);
        ProofJsonOut.Counts(writer, "verdicts", ProofResultWords.VERDICTS, tally.Verdicts);
        ProofJsonOut.Counts(writer, "executions", ProofResultWords.ROW_EXECUTIONS, tally.Executions);
        ProofJsonOut.Counts(writer, "counted", ProofRunWords.COUNTED, tally.Counted);
        ProofJsonOut.Counts(writer, "confirmations", ProofRunWords.CONFIRMATIONS, tally.Confirmations);
        ProofJsonOut.Counts(writer, "rechecks", ProofRunWords.RECHECKS, tally.Rechecks);
        ProofJsonOut.Numbers(writer, "sampled", tally.Sampled);
        ProofJsonOut.Numbers(writer, "sampled_accepted", tally.SampledAccepted);
        ProofJsonOut.Numbers(writer, "shared_exports", tally.SharedExports);
        writer.WriteString("sample_seed", run.SampleSeed);
        ProofJsonOut.Counts(writer, "assurance", ProofRunWords.ASSURANCES, tally.Assurance);

        // The axiom sets by how many accepted rows use them, the most used first; equal counts by the set's text.
        writer.WriteStartArray("axiom_sets");
        foreach (var (axioms, count) in tally.AxiomSets.OrderByDescending(set => set.Count).ThenBy(set => string.Join('\n', set.Axioms), StringComparer.Ordinal))
        {
            writer.WriteStartObject();
            ProofJsonOut.Texts(writer, "axioms", axioms);
            writer.WriteNumber("count", count);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();

        writer.WriteStartObject("heartbeats");
        writer.WriteNumber("budget", resolved.MaxHeartbeats);
        foreach (var path in new[] { ProofResultWords.POOL, ProofResultWords.FRESH })
        {
            var sorted = tally.HeartbeatsOf(path).Order().ToList();
            writer.WriteStartObject(path);
            writer.WriteNumber("rows", sorted.Count);
            ProofJsonOut.Number(writer, "min", sorted.Count == 0 ? null : sorted[0]);
            ProofJsonOut.Number(writer, "median", NearestRank(sorted, MEDIAN));
            ProofJsonOut.Number(writer, "p90", NearestRank(sorted, P90));
            ProofJsonOut.Number(writer, "max", sorted.Count == 0 ? null : sorted[^1]);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();

        writer.WriteStartObject("flips");
        writer.WriteNumber("count", tally.Flips.Count);
        ProofJsonOut.Numbers(writer, "indices", tally.Flips);
        writer.WriteEndObject();

        ProofJsonOut.Counts(writer, "error_kinds", ProofResultWords.ERROR_KINDS, tally.ErrorKinds);
        ProofJsonOut.Counts(writer, "expected", ProofRunWords.EXPECTED_AGREEMENTS, tally.Expected);

        writer.WriteStartObject("bytes_moved");
        writer.WriteNumber("packages", run.PackageBytes);
        writer.WriteNumber("results", run.ResultBytes);
        writer.WriteNumber("exports_uploaded", run.UploadedBytes);
        writer.WriteNumber("exports_downloaded", run.DownloadedBytes);
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static void WriteCopies(Utf8JsonWriter writer, IReadOnlyList<ProofVerificationResultData> copies, string verification)
    {
        writer.WriteStartArray("copies");
        var number = 0;
        foreach (var copy in copies.Where(copy => copy.Verification == verification))
        {
            writer.WriteStartObject();
            writer.WriteNumber("copy", ++number);
            writer.WriteString("outcome", copy.Outcome);
            writer.WriteString("execution", copy.Execution);
            ProofJsonOut.Seconds(writer, "seconds", copy.Seconds);
            ProofJsonOut.Number(writer, "peak_bytes", copy.PeakBytes);
            writer.WriteString("sandbox", copy.Sandbox);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    #endregion
}
