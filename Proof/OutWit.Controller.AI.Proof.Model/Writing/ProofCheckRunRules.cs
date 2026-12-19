using System.Text.Json;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofDocumentsValidator;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofJsonRead;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// The rules <see cref="ProofDocumentsValidator.CheckRun"/> holds a <c>check</c> run's documents to, read one row at a
/// time: the rows are the set's in order and the report and the provenance read them; the report counts them by every
/// word; the confirmations, <c>counted</c>, the sentences and the alarms follow from them. The samples and the
/// integrity document's counts have rules of their own (<see cref="ProofCheckSampleRules"/>,
/// <see cref="ProofCheckIntegrityRules"/>). Of a row nothing is kept but what is counted.
/// </summary>
internal sealed class ProofCheckRunRules
{
    #region Constants

    /// <summary>A count of the report and the member of a row it counts: the row's path to the word.</summary>
    private static readonly (string[] Count, Func<JsonElement, string?> Word)[] COUNTS =
    [
        (["statuses"], row => Text(row, "status")),
        (["verdicts"], row => Text(row, "verdict")),
        (["executions"], row => Text(row, "execution")),
        (["counted"], row => Text(row, "counted")),
        (["confirmations"], row => Text(row, "confirmation", "result")),
        (["assurance"], row => Text(row, "assurance")),
        (["expected"], row => Text(row, "expected_agreement")),
        (["error_kinds"], row => Text(row, "status") == ProofRunWords.OK && Text(row, "error_kind") is { Length: > 0 } kind ? kind : null),
        (["rechecks"], row => Text(row, "recheck", "result")),
        (["items", "refused_by_code"], row => Text(row, "status") == ProofRunWords.REFUSED ? Text(row, "code") : null)
    ];

    #endregion

    #region Fields

    private readonly List<ProofViolationData> m_found;

    private readonly JsonElement m_report;

    private readonly JsonElement m_integrity;

    private readonly JsonElement m_provenance;

    private readonly ProofCheckSampleRules m_samples;

    private readonly ProofCheckIntegrityRules m_disputes;

    private readonly Dictionary<string, long>[] m_counts = [.. COUNTS.Select(_ => new Dictionary<string, long>(StringComparer.Ordinal))];

    private long m_rows;

    private long m_refused;

    private bool m_cut;

    private bool m_allConfirmed = true;

    private bool m_acceptedRefused;

    private bool m_disputed;

    private bool m_belowTwo;

    private bool m_native;

    #endregion

    #region Constructors

    /// <summary>Makes the rules of a run.</summary>
    /// <param name="found">Where its violations are added.</param>
    /// <param name="report">The report.</param>
    /// <param name="integrity">The integrity document.</param>
    /// <param name="provenance">The provenance.</param>
    public ProofCheckRunRules(List<ProofViolationData> found, JsonElement report, JsonElement integrity, JsonElement provenance)
    {
        m_found = found;
        m_report = report;
        m_integrity = integrity;
        m_provenance = provenance;
        m_disputes = new ProofCheckIntegrityRules(found, integrity);
        m_samples = new ProofCheckSampleRules(found, report, m_disputes);
    }

    #endregion

    #region Functions

    /// <summary>Holds the next row of the results to the rules.</summary>
    /// <param name="row">The row; nothing of it is kept.</param>
    public void Add(JsonElement row)
    {
        var position = m_rows++;
        if (m_cut)
            ProofDocumentsValidator.Add(m_found, ROWS, $"results[{position - 1}] cut the set at a limit and a row follows it");

        m_cut = Text(row, "status") == ProofRunWords.REFUSED && Text(row, "code") is ProofRunRefusals.TOO_MANY_ITEMS or ProofRunRefusals.SET_TOO_LARGE;
        m_refused += Text(row, "status") == ProofRunWords.REFUSED ? 1 : 0;

        var index = Number(row, "index");
        if (index != position)
            ProofDocumentsValidator.Add(m_found, ROWS, $"results[{position}].index is {Shown(index)} where the set's order asks for {position}");

        for (var count = 0; count < COUNTS.Length; count++)
        {
            if (COUNTS[count].Word(row) is { } word)
                m_counts[count][word] = m_counts[count].GetValueOrDefault(word) + 1;
        }

        var native = Texts(row, "axioms").Any(ProofAxioms.IsNative);
        Confirmation(row, position, native);
        m_samples.Add(row, position, native);
        m_disputes.Add(row, position);

        Message(m_found, $"results[{position}].message", Text(row, "message"));
        Message(m_found, $"results[{position}].error.message", Text(row, "error", "message"));
    }

    /// <summary>Holds the other documents to what the rows came to.</summary>
    public void Finish()
    {
        Same(m_found, ROWS, "provenance.inputs.rows", Number(m_provenance, "inputs", "rows"), m_rows, "the rows of the results");
        Same(m_found, ROWS, "report.check.items.rows", Number(m_report, "check", "items", "rows"), m_rows, "the rows of the results");
        Same(m_found, ROWS, "report.check.bytes_read", Number(m_report, "check", "bytes_read"), Number(m_provenance, "inputs", "bytes_read"), "provenance.inputs.bytes_read");
        Same(m_found, ROWS, "report.check.truncated", Flag(m_report, "check", "truncated"), m_cut, "whether the last row cut the set");

        for (var count = 0; count < COUNTS.Length; count++)
            Compare(m_found, REPORT_COUNTS, $"report.check.{string.Join('.', COUNTS[count].Count)}", Counts(m_report, ["check", .. COUNTS[count].Count]), m_counts[count], "the rows");

        Same(m_found, REPORT_COUNTS, "report.check.items.refused", Number(m_report, "check", "items", "refused"), m_refused, "the refused rows");
        Same(m_found, REPORT_COUNTS, "report.check.items.accepted", Number(m_report, "check", "items", "accepted"), m_rows - m_refused, "the rows the set took");
        Same(m_found, REPORT_COUNTS, "report.check.flips.count", Number(m_report, "check", "flips", "count"), (long)Items(m_report, "check", "flips", "indices").Count, "the flips listed");
        Same(m_found, FULLY_CONFIRMED, "report.run.confirm.fully_confirmed", Flag(m_report, "run", "confirm", "fully_confirmed"), m_allConfirmed, "whether every accepted row was confirmed");

        Alarm(ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED, m_acceptedRefused, "a row accepted with its confirmation refused");
        Alarm(ProofRunWords.DISPUTED, m_disputed, "a disputed row or confirmation");
        Alarm(ProofRunWords.MACHINES_BELOW_TWO, m_belowTwo, "an accepted row that two machines did not confirm");

        var sentences = Texts(m_report, "messages");
        if (sentences.Contains(ProofSentences.NATIVE_ROWS, StringComparer.Ordinal) != m_native)
            ProofDocumentsValidator.Add(m_found, SENTENCES, $"report.messages {(m_native ? "lacks" : "has")} the sentence on rows that rest on a native evaluation, and the rows {(m_native ? "hold one" : "hold none")}");

        m_samples.Finish();
        m_disputes.Finish(m_counts[0], m_rows - m_refused);
    }

    /// <summary>Holds the counts of a document, by word, to others.</summary>
    /// <param name="found">Where the violations are added.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="path">The counts' path.</param>
    /// <param name="stated">The counts the document states.</param>
    /// <param name="counted">The counts that were counted.</param>
    /// <param name="of">What they were counted of.</param>
    internal static void Compare(List<ProofViolationData> found, string rule, string path, IReadOnlyDictionary<string, long> stated, IReadOnlyDictionary<string, long> counted, string of)
    {
        if (stated.Count == 0 && counted.Count > 0)
        {
            ProofDocumentsValidator.Add(found, UNREADABLE, $"{path} is missing or of another kind");
            return;
        }

        foreach (var word in stated.Keys.Union(counted.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            if (stated.GetValueOrDefault(word) != counted.GetValueOrDefault(word))
                ProofDocumentsValidator.Add(found, rule, $"{path}.{Shown(word)} is {stated.GetValueOrDefault(word)} where {of} give {counted.GetValueOrDefault(word)}");
        }
    }

    #endregion

    #region Tools

    /// <summary>A row's confirmation, what a metric counts of it, and the alarms it raises.</summary>
    private void Confirmation(JsonElement row, long position, bool native)
    {
        var accepted = Text(row, "verdict") == ProofResultWords.ACCEPTED;
        var confirmation = Text(row, "confirmation", "result");
        var counted = Text(row, "counted");
        if (counted == ProofRunWords.VERIFIED && confirmation != ProofRunWords.CONFIRMED)
            ProofDocumentsValidator.Add(m_found, VERIFIED_UNCONFIRMED, $"results[{position}] is counted verified with its confirmation {Shown(confirmation)}");

        var expected = !accepted ? ProofRunWords.NONE : confirmation == ProofRunWords.CONFIRMED ? ProofRunWords.VERIFIED : ProofRunWords.UNVERIFIED;
        if (counted != expected)
            ProofDocumentsValidator.Add(m_found, ProofDocumentsValidator.COUNTED, $"results[{position}].counted is {Shown(counted)} where its verdict and confirmation make it '{expected}'");

        m_disputed |= Text(row, "status") == ProofRunWords.DISPUTED || confirmation == ProofRunWords.DISPUTED;
        if (!accepted)
            return;

        m_native |= native;
        m_allConfirmed &= confirmation == ProofRunWords.CONFIRMED;
        m_acceptedRefused |= confirmation == ProofRunWords.REFUSED;
        m_belowTwo |= !native && confirmation != ProofRunWords.NOT_ASKED && !(Number(row, "confirmation", "machines") >= Settlement.ProofRowSettlement.MACHINES);

        // Neither can be confirmed: no kernel checks the one, and there is nothing to check of the other.
        if (confirmation != ProofRunWords.UNAVAILABLE && (native || Text(row, "export_sha256") == null))
            ProofDocumentsValidator.Add(m_found, VERIFIED_UNCONFIRMED, $"results[{position}] {(native ? "rests on a native evaluation" : "has no export")} and its confirmation is {Shown(confirmation)}");
    }

    private void Alarm(string alarm, bool raised, string why)
    {
        if (Texts(m_integrity, "alarms").Contains(alarm) != raised)
            ProofDocumentsValidator.Add(m_found, ALARMS_ROWS, raised ? $"integrity.alarms lacks {alarm}: {why}" : $"integrity.alarms has {alarm} without {why}");
    }

    #endregion
}
