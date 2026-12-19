using System.Text.Json;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofDocumentsValidator;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofJsonRead;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// What the integrity document of a <c>check</c> run says of the rows, held to them: every disputed row and every one
/// three more machines settled is among its disputes with the outcome the row has, the summary counts the disputes it
/// lists, and the rows without a result and those on one machine's word are as many as the results hold.
/// </summary>
internal sealed class ProofCheckIntegrityRules
{
    #region Fields

    private readonly List<ProofViolationData> m_found;

    private readonly JsonElement m_integrity;

    private readonly Dictionary<long, string?> m_listed = [];

    private readonly Dictionary<long, string?> m_before = [];

    private readonly Dictionary<string, long> m_causes = new(StringComparer.Ordinal);

    private readonly Dictionary<string, long> m_outcomes = new(StringComparer.Ordinal);

    private readonly Dictionary<string, long> m_silent = new(StringComparer.Ordinal);

    private long m_disputes;

    private long m_last = -1;

    private long m_oneCopy;

    #endregion

    #region Constructors

    /// <summary>Makes the rules of a run.</summary>
    /// <param name="found">Where its violations are added.</param>
    /// <param name="integrity">The integrity document.</param>
    public ProofCheckIntegrityRules(List<ProofViolationData> found, JsonElement integrity)
    {
        m_found = found;
        m_integrity = integrity;
        foreach (var dispute in Items(integrity, "disputes"))
        {
            var index = Number(dispute, "index");
            if (index is not { } row || !m_listed.TryAdd(row, Text(dispute, "outcome")) || row <= m_last)
                ProofDocumentsValidator.Add(found, INTEGRITY_ROWS, $"integrity.disputes[{m_disputes}] is of no row, or not in the rows' order");

            if (index is { } listed)
                m_before[listed] = Text(dispute, "before");

            m_last = index ?? m_last;
            m_disputes++;
            Count(m_causes, Text(dispute, "cause"));
            Count(m_outcomes, Text(dispute, "outcome"));
        }
    }

    #endregion

    #region Functions

    /// <summary>Whether a row went to three more machines.</summary>
    /// <param name="position">The row.</param>
    /// <returns>Whether the document lists it.</returns>
    public bool IsListed(long position)
    {
        return m_listed.ContainsKey(position);
    }

    /// <summary>What a row three more machines were asked about stood on before, as the document says it.</summary>
    /// <param name="position">The row.</param>
    /// <returns>The verdict; empty when no answer stood; null when the document does not list the row or says nothing.</returns>
    public string? Before(long position)
    {
        return m_before.GetValueOrDefault(position);
    }

    /// <summary>Looks at the next row.</summary>
    /// <param name="row">The row.</param>
    /// <param name="position">Its place.</param>
    public void Add(JsonElement row, long position)
    {
        var status = Text(row, "status");
        if (status == ProofRunWords.NO_RESULT)
            Count(m_silent, Text(row, "code"));

        if (status == ProofRunWords.OK && Text(row, "settled_by") == ProofRunWords.ONE_COPY)
            m_oneCopy++;

        var outcome = status == ProofRunWords.DISPUTED ? Text(row, "code") : Text(row, "settled_by") == ProofRunWords.DISPUTE ? ProofRunWords.RESOLVED : null;
        var listed = m_listed.GetValueOrDefault(position);
        if (outcome != null && listed != outcome)
            ProofDocumentsValidator.Add(m_found, INTEGRITY_ROWS, $"results[{position}] went to three more machines with the outcome {Shown(outcome)}, and integrity.disputes has {Shown(listed)}");
        else if (outcome == null && listed == ProofRunWords.RESOLVED)
            ProofDocumentsValidator.Add(m_found, INTEGRITY_ROWS, $"integrity.disputes says that three more machines settled results[{position}], and the row does not");
        else if (listed != null && status is not (ProofRunWords.OK or ProofRunWords.DISPUTED))
            ProofDocumentsValidator.Add(m_found, INTEGRITY_ROWS, $"integrity.disputes lists results[{position}], which no machine answered");
    }

    /// <summary>Holds the summary to what was counted.</summary>
    /// <param name="statuses">The rows by status.</param>
    /// <param name="taken">The rows the set took.</param>
    public void Finish(IReadOnlyDictionary<string, long> statuses, long taken)
    {
        Same(m_found, INTEGRITY_ROWS, "integrity.summary.disputes", Number(m_integrity, "summary", "disputes"), m_disputes, "the disputes it lists");
        Same(m_found, INTEGRITY_ROWS, "integrity.summary.disputes_resolved", Number(m_integrity, "summary", "disputes_resolved"), m_outcomes.GetValueOrDefault(ProofRunWords.RESOLVED), "the resolved disputes it lists");
        Same(m_found, INTEGRITY_ROWS, "integrity.summary.disputed", Number(m_integrity, "summary", "disputed"), statuses.GetValueOrDefault(ProofRunWords.DISPUTED), "the disputed rows");
        Same(m_found, INTEGRITY_ROWS, "integrity.summary.one_copy", Number(m_integrity, "summary", "one_copy"), m_oneCopy, "the rows on one machine's word");
        Same(m_found, INTEGRITY_ROWS, "integrity.summary.no_result", Number(m_integrity, "summary", "no_result"), statuses.GetValueOrDefault(ProofRunWords.NO_RESULT), "the rows without a result");
        ProofCheckRunRules.Compare(m_found, INTEGRITY_ROWS, "integrity.summary.dispute_causes", Counts(m_integrity, "summary", "dispute_causes"), m_causes, "its disputes");
        ProofCheckRunRules.Compare(m_found, INTEGRITY_ROWS, "integrity.summary.dispute_outcomes", Counts(m_integrity, "summary", "dispute_outcomes"), m_outcomes, "its disputes");
        ProofCheckRunRules.Compare(m_found, INTEGRITY_ROWS, "integrity.summary.no_result_by_reason", Counts(m_integrity, "summary", "no_result_by_reason"), m_silent, "the rows");

        if (Number(m_integrity, "summary", "repairs") is { } repairs && repairs > taken)
            ProofDocumentsValidator.Add(m_found, INTEGRITY_ROWS, $"integrity.summary.repairs is {repairs} where the set took {taken} rows");

        if (m_listed.Keys.Any(row => row < 0 || row >= taken + statuses.GetValueOrDefault(ProofRunWords.REFUSED)))
            ProofDocumentsValidator.Add(m_found, INTEGRITY_ROWS, "integrity.disputes lists a row the results do not hold");
    }

    #endregion

    #region Tools

    private static void Count(Dictionary<string, long> counts, string? word)
    {
        if (word != null)
            counts[word] = counts.GetValueOrDefault(word) + 1;
    }

    #endregion
}
