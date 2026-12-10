using System.Text.Json;
using OutWit.Controller.AI.Proof.Live.Leaks;
using OutWit.Controller.AI.Proof.Model;
using static OutWit.Controller.AI.Proof.Live.Documents.ProofLiveJson;

namespace OutWit.Controller.AI.Proof.Live.Documents;

/// <summary>
/// The summary of a <c>check</c> run, from its report, its integrity document and its rows: what it
/// ran with, the items taken and refused, the statuses, verdicts, executions and what a metric
/// counts, the confirmations and the re-checks, the agreement with the labels, the copies, disputes
/// and lies, the binding, and the first rows that are no settled answer. A line that starts with
/// <c>!!!</c> is one a lab must not miss; the alarms the integrity document raises, a row that is
/// disputed or has no result, and a label the settled verdict disagrees with make the run alarming.
/// </summary>
internal sealed class ProofLiveCheckSummary
{
    #region Constants

    /// <summary>The most rows that are no settled answer printed.</summary>
    public const int SHOWN_ROWS = 10;

    #endregion

    #region Fields

    private readonly TextWriter m_output;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the summary.
    /// </summary>
    /// <param name="output">Where the lines go.</param>
    public ProofLiveCheckSummary(TextWriter output)
    {
        m_output = output;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Prints the summary of the run whose documents lie in a folder.
    /// </summary>
    /// <param name="folder">The folder.</param>
    /// <returns>What makes the run alarming, one short phrase each; none when nothing does.</returns>
    public IReadOnlyList<string> Print(string folder)
    {
        var alarms = new List<string>();
        var report = Read(Path.Combine(folder, ProofLiveDocuments.REPORT.File)) ?? default;
        var integrity = Read(Path.Combine(folder, ProofLiveDocuments.INTEGRITY.File)) ?? default;
        var check = At(report, "check");
        var summary = At(integrity, "summary");

        Line("options", $"{Text(report, "run", "options", "profile")}, max_heartbeats {Text(report, "run", "options", "max_heartbeats")}, hard_cap_s {Text(report, "run", "options", "hard_cap_s")}, " +
                        $"axioms {string.Join(" ", Strings(report, "run", "options", "permitted_axioms"))}, allow_native {Text(report, "run", "options", "allow_native")}, " +
                        $"confirm {Text(report, "run", "options", "confirm")} ({Text(report, "run", "options", "confirm_rate")}), recheck_rate {Text(report, "run", "options", "recheck_rate")}");
        Line("items", $"{Number(check, "items", "rows")} row(s): {Number(check, "items", "accepted")} taken, {Number(check, "items", "refused")} refused " +
                      $"({NonZero(check, "items", "refused_by_code")}){(Text(check, "truncated") == "true" ? "; THE SET WAS CUT AT A LIMIT" : "")}");
        Line("statuses", NonZero(check, "statuses"));
        Line("verdicts", NonZero(check, "verdicts"));
        Line("executions", NonZero(check, "executions"));
        Line("counted", NonZero(check, "counted"));
        Line("confirmed", $"{NonZero(check, "confirmations")}; every acceptance confirmed: {Text(report, "run", "confirm", "fully_confirmed")}");
        Line("rechecks", $"{NonZero(check, "rechecks")}; sampled {Strings(check, "sampled").Count}, sampled among the accepted {Strings(check, "sampled_accepted").Count}, " +
                         $"shared exports {Strings(check, "shared_exports").Count}");
        Line("assurance", NonZero(check, "assurance"));
        Line("labels", NonZero(check, "expected"));
        Line("flips", $"{Number(check, "flips", "count")} (two answers on either side of the budget)");
        Line("copies", $"{Number(summary, "copies_made")} made, {Number(summary, "compared")} compared, {Number(summary, "agreements")} agreed, {Number(summary, "disagreements")} disagreed, " +
                       $"{Number(summary, "one_copy")} on one copy");
        Line("disputes", $"{Number(summary, "disputes")}, {Number(summary, "disputes_resolved")} resolved, {Number(summary, "disputed")} standing ({NonZero(summary, "dispute_causes")})");
        Line("lies", $"{Number(summary, "lies")} on {Number(summary, "items_with_lies")} item(s)", Number(summary, "lies") > 0);
        Line("repairs", $"{Number(summary, "repairs")} ({NonZero(summary, "repairs_by_reason")}); without a result {Number(summary, "no_result")} ({NonZero(summary, "no_result_by_reason")})");
        Line("refused", $"{Number(summary, "rejected_results")} result(s) refused ({NonZero(summary, "rejected")}); node faults {Number(summary, "node_faults")} ({NonZero(summary, "node_faults_by_code")})");
        Line("binding", $"{Text(summary, "binding")}: {Number(summary, "results_bound")} result(s) bound, {Number(summary, "results_unbound")} not");

        foreach (var alarm in Strings(integrity, "alarms"))
            alarms.Add(alarm);

        if (Number(check, "statuses", ProofRunWords.DISPUTED) > 0)
            alarms.Add($"{Number(check, "statuses", ProofRunWords.DISPUTED)} disputed row(s)");

        if (Number(check, "statuses", ProofRunWords.NO_RESULT) > 0)
            alarms.Add($"{Number(check, "statuses", ProofRunWords.NO_RESULT)} row(s) without a result");

        if (Number(check, "expected", ProofRunWords.DISAGREE) > 0)
            alarms.Add($"{Number(check, "expected", ProofRunWords.DISAGREE)} verdict(s) against the label");

        Line("alarms", alarms.Count == 0 ? "none" : string.Join(", ", alarms), alarms.Count > 0);
        PrintRows(Path.Combine(folder, ProofLiveDocuments.RESULTS.File));
        return alarms;
    }

    /// <summary>
    /// The word a row comes to, as a kit names it: the verdict of a settled answer whose program
    /// completed; the execution of one that did not (<c>timeout</c>, <c>memory_cap</c>,
    /// <c>crashed</c>, ...); <c>refused:</c> and the code of a refused row; the status of a row
    /// without a settled answer (<c>no_result</c>, <c>disputed</c>).
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>The word.</returns>
    public static string Outcome(JsonElement row)
    {
        var status = Text(row, "status");
        if (status == ProofRunWords.REFUSED)
            return $"{ProofRunWords.REFUSED}:{Text(row, "code")}";

        if (status != ProofRunWords.OK)
            return status;

        var execution = Text(row, "execution");
        return execution == ProofResultWords.COMPLETED ? Text(row, "verdict") : execution;
    }

    #endregion

    #region Tools

    /// <summary>The first rows that are no settled answer, each by its index, its id and its word.</summary>
    private void PrintRows(string path)
    {
        var shown = 0;
        var more = 0;
        try
        {
            foreach (var row in Rows(path))
            {
                var status = Text(row, "status");
                if (status is ProofRunWords.OK or ProofRunWords.REFUSED && Text(row, "execution") is ProofResultWords.COMPLETED or "none")
                    continue;

                if (shown++ < SHOWN_ROWS)
                    Line("", $"row {Text(row, "index")} ({Text(row, "id")}): {Outcome(row)}", status is ProofRunWords.DISPUTED or ProofRunWords.NO_RESULT);
                else
                    more++;
            }
        }
        catch (JsonException)
        {
            return;
        }

        if (more > 0)
            Line("", $"and {more} more row(s) that are no settled answer");
    }

    private static string NonZero(JsonElement element, params string[] names)
    {
        var value = At(element, names);
        if (value.ValueKind != JsonValueKind.Object)
            return UNKNOWN;

        var counts = value.EnumerateObject().Where(member => member.Value.ValueKind != JsonValueKind.Number || member.Value.GetRawText() != "0")
            .Select(member => $"{member.Name} {(member.Value.ValueKind == JsonValueKind.String ? member.Value.GetString() : member.Value.GetRawText())}").ToList();
        return counts.Count == 0 ? "-" : string.Join(", ", counts);
    }

    private void Line(string label, string text, bool loud = false)
    {
        var prefix = loud ? ProofLiveGuard.LOUD : "  ";
        m_output.WriteLine(label.Length == 0 ? $"{prefix}{"",-10}  {text}" : $"{prefix}{label,-10}: {text}");
    }

    #endregion
}
