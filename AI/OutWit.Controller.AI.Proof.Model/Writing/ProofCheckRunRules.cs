using System.Text.Json;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofDocumentsValidator;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofJsonRead;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// The rules <see cref="ProofDocumentsValidator.CheckRun"/> holds a <c>check</c> run's documents to:
/// the rows are the set's in order and the report and the provenance read them; the report counts
/// them by every word; the confirmations, <c>counted</c> and the alarms follow from them.
/// </summary>
internal static class ProofCheckRunRules
{
    #region Constants

    /// <summary>A count of the report and the member of a row it counts: the row's path to the word.</summary>
    private static readonly (string Count, string[] Member)[] COUNTS =
    [
        ("statuses", ["status"]),
        ("verdicts", ["verdict"]),
        ("executions", ["execution"]),
        ("counted", ["counted"]),
        ("confirmations", ["confirmation", "result"]),
        ("assurance", ["assurance"]),
        ("expected", ["expected_agreement"])
    ];

    #endregion

    #region Functions

    /// <summary>The rows are the set's, in order, and the report and the provenance read them.</summary>
    public static void Rows(List<ProofViolationData> found, IReadOnlyList<JsonElement> rows, JsonElement report, JsonElement provenance)
    {
        for (var position = 0; position < rows.Count; position++)
        {
            var index = Number(rows[position], "index");
            if (index != position)
                Add(found, ROWS, $"results[{position}].index is {Shown(index)} where the set's order asks for {position}");

            if (position < rows.Count - 1 && IsCut(rows[position]))
                Add(found, ROWS, $"results[{position}] cut the set at a limit and a row follows it");
        }

        Same(found, ROWS, "provenance.inputs.rows", Number(provenance, "inputs", "rows"), (long)rows.Count, "the rows of the results");
        Same(found, ROWS, "report.check.items.rows", Number(report, "check", "items", "rows"), (long)rows.Count, "the rows of the results");
        Same(found, ROWS, "report.check.bytes_read", Number(report, "check", "bytes_read"), Number(provenance, "inputs", "bytes_read"), "provenance.inputs.bytes_read");
        Same(found, ROWS, "report.check.truncated", Flag(report, "check", "truncated"), rows.Count > 0 && IsCut(rows[^1]), "whether the last row cut the set");
    }

    /// <summary>The report counts the rows by every word.</summary>
    public static void ReportCounts(List<ProofViolationData> found, IReadOnlyList<JsonElement> rows, JsonElement report)
    {
        foreach (var (count, member) in COUNTS)
            Compare(found, $"report.check.{count}", Counts(report, "check", count), Tally(rows, row => Text(row, member)));

        Compare(found, "report.check.error_kinds", Counts(report, "check", "error_kinds"),
            Tally(rows, row => Text(row, "status") == ProofRunWords.OK && Text(row, "error_kind") is { Length: > 0 } kind ? kind : null));
        Compare(found, "report.check.rechecks", Counts(report, "check", "rechecks"), Tally(rows, row => Text(row, "recheck", "result")));
        Compare(found, "report.check.items.refused_by_code", Counts(report, "check", "items", "refused_by_code"),
            Tally(rows, row => Text(row, "status") == ProofRunWords.REFUSED ? Text(row, "code") : null));

        var refused = rows.LongCount(row => Text(row, "status") == ProofRunWords.REFUSED);
        Same(found, REPORT_COUNTS, "report.check.items.refused", Number(report, "check", "items", "refused"), refused, "the refused rows");
        Same(found, REPORT_COUNTS, "report.check.items.accepted", Number(report, "check", "items", "accepted"), rows.Count - refused, "the rows the set took");
        Same(found, REPORT_COUNTS, "report.check.flips.count", Number(report, "check", "flips", "count"), (long)Items(report, "check", "flips", "indices").Count,
            "the flips listed");

        var sampled = Items(report, "check", "sampled").Where(item => item.ValueKind == JsonValueKind.Number).Select(item => item.GetInt64()).ToHashSet();
        foreach (var row in rows.Where(row => At(row, "recheck") is { ValueKind: JsonValueKind.Object }))
        {
            if (Number(row, "index") is { } index && !sampled.Contains(index))
                Add(found, REPORT_COUNTS, $"results[{index}] was re-checked and report.check.sampled does not list it");
        }
    }

    /// <summary>The confirmations, <c>counted</c>, <c>fully_confirmed</c> and the alarms of the rows.</summary>
    public static void Confirmations(List<ProofViolationData> found, IReadOnlyList<JsonElement> rows, JsonElement report, JsonElement integrity)
    {
        var allConfirmed = true;
        var acceptedRefused = false;
        var disputed = false;
        for (var position = 0; position < rows.Count; position++)
        {
            var row = rows[position];
            var accepted = Text(row, "verdict") == ProofResultWords.ACCEPTED;
            var confirmation = Text(row, "confirmation", "result");
            var counted = Text(row, "counted");
            if (counted == ProofRunWords.VERIFIED && confirmation != ProofRunWords.CONFIRMED)
                Add(found, VERIFIED_UNCONFIRMED, $"results[{position}] is counted verified with its confirmation {Shown(confirmation)}");

            var expected = !accepted ? ProofRunWords.NONE : confirmation == ProofRunWords.CONFIRMED ? ProofRunWords.VERIFIED : ProofRunWords.UNVERIFIED;
            if (counted != expected)
                Add(found, ProofDocumentsValidator.COUNTED, $"results[{position}].counted is {Shown(counted)} where its verdict and confirmation make it '{expected}'");

            allConfirmed &= !accepted || confirmation == ProofRunWords.CONFIRMED;
            acceptedRefused |= accepted && confirmation == ProofRunWords.REFUSED;
            disputed |= Text(row, "status") == ProofRunWords.DISPUTED || confirmation == ProofRunWords.DISPUTED;
        }

        Same(found, FULLY_CONFIRMED, "report.run.confirm.fully_confirmed", Flag(report, "run", "confirm", "fully_confirmed"), allConfirmed,
            "whether every accepted row was confirmed");

        var alarms = Texts(integrity, "alarms");
        Alarm(found, alarms, ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED, acceptedRefused, "a row accepted with its confirmation refused");
        Alarm(found, alarms, ProofRunWords.DISPUTED, disputed, "a disputed row or confirmation");
    }

    #endregion

    #region Tools

    private static bool IsCut(JsonElement row)
    {
        return Text(row, "status") == ProofRunWords.REFUSED && Text(row, "code") is ProofRunRefusals.TOO_MANY_ITEMS or ProofRunRefusals.SET_TOO_LARGE;
    }

    private static Dictionary<string, long> Tally(IReadOnlyList<JsonElement> rows, Func<JsonElement, string?> word)
    {
        var tally = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            if (word(row) is { } value)
                tally[value] = tally.GetValueOrDefault(value) + 1;
        }

        return tally;
    }

    private static void Compare(List<ProofViolationData> found, string path, Dictionary<string, long> report, Dictionary<string, long> rows)
    {
        if (report.Count == 0 && rows.Count > 0)
        {
            Add(found, UNREADABLE, $"{path} is missing or of another kind");
            return;
        }

        foreach (var word in report.Keys.Union(rows.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            if (report.GetValueOrDefault(word) != rows.GetValueOrDefault(word))
                Add(found, REPORT_COUNTS, $"{path}.{Shown(word)} is {report.GetValueOrDefault(word)} where the rows give {rows.GetValueOrDefault(word)}");
        }
    }

    private static void Alarm(List<ProofViolationData> found, IReadOnlyList<string> alarms, string alarm, bool raised, string why)
    {
        if (alarms.Contains(alarm) != raised)
            Add(found, ALARMS_ROWS, raised ? $"integrity.alarms lacks {alarm}: {why}" : $"integrity.alarms has {alarm} without {why}");
    }

    #endregion
}
