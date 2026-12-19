using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// Writes the results of a <c>check</c> run (<c>proof-results/1</c>, <c>docs/proof-results.schema.json</c>):
/// one JSON line an item of the set, in the set's order, refused items included. Every word of a row
/// comes from its settlement (<see cref="ProofRowSettlement"/>); what the settlement leaves out
/// (<see cref="ProofPresenceRules.Row"/>) is written null, <c>none</c> or empty; the first error, the
/// axioms, the heartbeats and the accepted export's digest come from the node's row of the copy that
/// gave the settled answer. A row names no machine and no platform: how many copies and machines,
/// never which. The members are written in one fixed order, and each row is counted into the run's
/// <see cref="ProofCheckTally"/> as it is written, so the report and the integrity document count the
/// rows the results carry.
/// </summary>
public static class ProofResultsWriter
{
    #region Constants

    private const byte LINE_FEED = (byte)'\n';

    #endregion

    #region Functions

    /// <summary>Writes one row, and counts it.</summary>
    /// <param name="stream">The results.</param>
    /// <param name="row">The row's data.</param>
    /// <param name="tally">The run's tally: the row is counted into it.</param>
    /// <returns>What the row's state settled to.</returns>
    /// <exception cref="ArgumentNullException">A parameter is null.</exception>
    /// <exception cref="ProofDocumentException">The row is not one the contract allows: nothing was written.</exception>
    public static ProofRowSettlementData Write(Stream stream, ProofResultsRowData row, ProofCheckTally tally)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(tally);

        var settled = ProofRowSettlement.Settle(row.State);
        var problems = Problems(row, settled, tally);
        if (problems.Count > 0)
            throw new ProofDocumentException(problems);

        var demands = ProofPresenceRules.Row(settled).ToDictionary(demand => demand.Member, demand => demand.Demand, StringComparer.Ordinal);
        var answer = settled.Status == ProofRunWords.OK ? row.Answer : null;
        var axioms = demands.ContainsKey(ProofPresenceRules.ROW_AXIOMS) ? [] : ProofAxioms.Canonical(answer?.Axioms ?? []);
        var heartbeats = demands.ContainsKey(ProofPresenceRules.ROW_HEARTBEATS) || !settled.HeartbeatsKept ? null : answer?.Heartbeats;

        using (var writer = new Utf8JsonWriter(stream, ProofJsonOut.OPTIONS))
        {
            writer.WriteStartObject();
            writer.WriteNumber("index", row.Index);
            writer.WriteString("id", row.Id);
            writer.WriteString("status", settled.Status);
            writer.WriteString("code", settled.Code);

            var refusal = settled.Status == ProofRunWords.REFUSED ? row.Refusal : null;
            ProofJsonOut.Message(writer, "message", refusal?.Reason);
            writer.WriteString("field", refusal?.Field ?? "");
            writer.WriteNumber("line", refusal?.Line ?? 0);

            writer.WriteString("verdict", settled.Verdict);
            writer.WriteString("execution", settled.Execution);
            WriteError(writer, demands.ContainsKey(ProofPresenceRules.ROW_ERROR) ? null : answer?.Error);
            writer.WriteString("error_kind", answer?.ErrorKind ?? "");
            writer.WriteNumber("errors", answer?.Errors ?? 0);
            ProofJsonOut.Texts(writer, "axioms", axioms);
            ProofJsonOut.Number(writer, "heartbeats", heartbeats);
            writer.WriteString("path", settled.Path);
            ProofJsonOut.Text(writer, "export_sha256", settled.Verdict == ProofResultWords.ACCEPTED && !string.IsNullOrEmpty(answer?.ExportSha256) ? answer.ExportSha256 : null);

            WriteConfirmation(writer, settled);
            writer.WriteString("counted", settled.Counted);
            WriteRecheck(writer, settled, row);
            writer.WriteNumber("copies", settled.Copies);
            writer.WriteString("settled_by", settled.SettledBy);
            writer.WriteString("assurance", settled.Assurance);
            writer.WriteString("expected", Expected(row.State.Expected));
            writer.WriteString("expected_agreement", settled.ExpectedAgreement);
            writer.WriteString("tags", row.Tags);
            writer.WriteEndObject();
        }

        stream.WriteByte(LINE_FEED);
        tally.Add(row, settled, axioms, heartbeats);
        return settled;
    }

    #endregion

    #region Tools

    private static List<string> Problems(ProofResultsRowData row, ProofRowSettlementData settled, ProofCheckTally tally)
    {
        var problems = new List<string>();
        if (row.Index != tally.Rows)
            problems.Add($"index is {row.Index} where the set's order asks for {tally.Rows}");

        if (tally.Truncated)
            problems.Add("a row follows the one that cut the set at a limit");

        if (row.Id is null || row.Id.Length > 64 || !row.Id.All(IsIdCharacter))
            problems.Add("id is not 1 to 64 of A-Z a-z 0-9 . _ -, nor empty");

        if (row.Tags is null || ProofItemSetText.Characters(row.Tags) > ProofInputLimits.TAGS_CHARACTERS)
            problems.Add($"tags is longer than {ProofInputLimits.TAGS_CHARACTERS} characters");

        var answered = settled.Status is ProofRunWords.OK;
        if (answered && row.Answer is null)
            problems.Add("an answered row comes without the node's row of its settled copy");

        if (answered && row.Answer is not null && row.Answer.Verdict != settled.Verdict)
            problems.Add($"verdict: the node's row says '{Token(row.Answer.Verdict)}' where the settlement says '{settled.Verdict}'");

        if (answered && !string.IsNullOrEmpty(row.Answer?.ErrorKind) && !ProofResultWords.ERROR_KINDS.Contains(row.Answer.ErrorKind, StringComparer.Ordinal))
            problems.Add($"error_kind '{Token(row.Answer.ErrorKind)}' is no class of a first error");

        // A machine that could not make the export of what it accepted leaves the row without one, and then nobody confirmed it.
        if (settled.Verdict == ProofResultWords.ACCEPTED && !ProofJsonOut.IsDigest(row.Answer?.ExportSha256)
            && (!string.IsNullOrEmpty(row.Answer?.ExportSha256) || settled.ConfirmationResult != ProofRunWords.UNAVAILABLE))
            problems.Add("export_sha256 of an accepted row is not 64 lower-case hexadecimal digits, or it is missing from a row that was to be confirmed");

        if (settled.Status == ProofRunWords.REFUSED)
        {
            if (row.Refusal is null)
                problems.Add("a refused row comes without its refusal");
            else if (row.Refusal.Code != settled.Code)
                problems.Add($"code: the refusal says '{Token(row.Refusal.Code)}' where the row's state says '{settled.Code}'");
            else if (!ProofDocumentWords.FIELDS.Contains(row.Refusal.Field ?? "", StringComparer.Ordinal))
                problems.Add("field is not challenge, solution or empty");
        }

        return problems;
    }

    private static void WriteError(Utf8JsonWriter writer, ProofErrorData? error)
    {
        if (error is null)
        {
            writer.WriteNull("error");
            return;
        }

        writer.WriteStartObject("error");
        writer.WriteNumber("line", error.Line);
        writer.WriteNumber("column", error.Column);
        ProofJsonOut.Message(writer, "message", error.Message);
        writer.WriteEndObject();
    }

    private static void WriteConfirmation(Utf8JsonWriter writer, ProofRowSettlementData settled)
    {
        writer.WriteStartObject("confirmation");
        writer.WriteString("result", settled.ConfirmationResult);
        writer.WriteString("scope", settled.ConfirmationScope);
        writer.WriteString("code", settled.ConfirmationCode);
        writer.WriteNumber("copies", settled.ConfirmationCopies);
        writer.WriteNumber("machines", settled.ConfirmationMachines);
        writer.WriteString("settled_by", settled.ConfirmationSettledBy);
        writer.WriteEndObject();
    }

    private static void WriteRecheck(Utf8JsonWriter writer, ProofRowSettlementData settled, ProofResultsRowData row)
    {
        var recheck = row.State.Recheck;
        if (settled.RecheckResult is null)
        {
            writer.WriteNull("recheck");
            return;
        }

        writer.WriteStartObject("recheck");
        writer.WriteString("reason", row.SharedExport ? ProofRunWords.SHARED_EXPORT : ProofRunWords.SAMPLE);
        writer.WriteString("result", settled.RecheckResult);
        writer.WriteString("verdict", settled.RecheckVerdict ?? ProofResultWords.NONE);
        writer.WriteNumber("copies", recheck?.Copies ?? 0);
        writer.WriteNumber("machines", recheck?.Machines ?? 0);
        writer.WriteEndObject();
    }

    private static string Expected(string? expected)
    {
        return expected is ProofResultWords.ACCEPTED or ProofRunWords.NOT_ACCEPTED ? expected : ProofRunWords.NONE;
    }

    /// <summary>A word of the caller's as a problem names it: at most 64 characters.</summary>
    private static string Token(string? text)
    {
        return text is null ? "null" : text.Length <= 64 ? text : text[..64];
    }

    private static bool IsIdCharacter(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-';
    }

    #endregion
}
