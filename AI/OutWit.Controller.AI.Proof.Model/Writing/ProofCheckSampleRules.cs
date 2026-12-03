using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Settlement;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofDocumentsValidator;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofJsonRead;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// The samples of a <c>check</c> run made again from the seed its report names (<see cref="ProofSample"/>): the rows
/// that were checked again are those the seed chooses of the rows that could be, and with <c>confirm: sample</c> so
/// are the accepted rows that were asked of other machines. A run whose samples are others was not drawn by its seed.
/// </summary>
internal sealed class ProofCheckSampleRules
{
    #region Fields

    private readonly List<ProofViolationData> m_found;

    private readonly JsonElement m_report;

    private readonly ProofCheckIntegrityRules m_disputes;

    private readonly List<int> m_sampled;

    private readonly HashSet<long> m_chosen;

    private readonly List<int> m_eligible = [];

    private readonly List<int> m_confirmable = [];

    private readonly List<int> m_asked = [];

    private bool m_notAsked;

    #endregion

    #region Constructors

    /// <summary>Makes the rules of a run.</summary>
    /// <param name="found">Where its violations are added.</param>
    /// <param name="report">The report.</param>
    /// <param name="disputes">The run's disputes, as its integrity document lists them.</param>
    public ProofCheckSampleRules(List<ProofViolationData> found, JsonElement report, ProofCheckIntegrityRules disputes)
    {
        m_found = found;
        m_report = report;
        m_disputes = disputes;
        m_sampled = [.. Items(report, "check", "sampled").Where(item => item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out _)).Select(item => item.GetInt32())];
        m_chosen = [.. m_sampled];
    }

    #endregion

    #region Functions

    /// <summary>Looks at the next row.</summary>
    /// <param name="row">The row.</param>
    /// <param name="position">Its place.</param>
    /// <param name="native">Whether it rests on a native evaluation.</param>
    public void Add(JsonElement row, long position, bool native)
    {
        var sampled = m_chosen.Contains(position);
        if (!sampled && At(row, "recheck") is { ValueKind: JsonValueKind.Object })
            ProofDocumentsValidator.Add(m_found, REPORT_COUNTS, $"results[{position}] was re-checked and report.check.sampled does not list it");

        // What could be chosen: a settled answer, no acceptance, on one machine's word. The chosen ones were that before the re-check.
        var verdict = Text(row, "verdict");
        if (sampled || (verdict != null && ProofSample.ELIGIBLE.Contains(verdict) && Text(row, "settled_by") == ProofRunWords.ONE_COPY && !m_disputes.IsListed(position)))
            m_eligible.Add((int)position);

        if (verdict != ProofResultWords.ACCEPTED)
            return;

        var asked = Text(row, "confirmation", "result") != ProofRunWords.NOT_ASKED;
        m_notAsked |= !asked;
        if (native || Text(row, "export_sha256") == null)
            return;

        m_confirmable.Add((int)position);
        if (asked)
            m_asked.Add((int)position);
    }

    /// <summary>Makes the samples again.</summary>
    public void Finish()
    {
        var seed = Text(m_report, "check", "sample_seed");
        if (!ProofSample.IsSeed(seed))
        {
            ProofDocumentsValidator.Add(m_found, UNREADABLE, "report.check.sample_seed is missing or no seed");
            return;
        }

        if (Real(m_report, "run", "options", "recheck_rate") is not { } rate)
            ProofDocumentsValidator.Add(m_found, UNREADABLE, "report.run.options.recheck_rate is missing or of another kind");
        else if (!ProofSample.Rechecked(seed!, m_eligible, rate).SequenceEqual(m_sampled))
            ProofDocumentsValidator.Add(m_found, SAMPLE, $"report.check.sampled is not what its seed chooses of the {m_eligible.Count} rows that could be checked again");

        if (Text(m_report, "run", "options", "confirm") != ProofRunWords.SAMPLE)
        {
            if (m_notAsked)
                ProofDocumentsValidator.Add(m_found, SAMPLE, "a row's confirmation is 'not_asked' in a run that confirms every accepted row");

            return;
        }

        if (Real(m_report, "run", "options", "confirm_rate") is not { } confirmed)
            ProofDocumentsValidator.Add(m_found, UNREADABLE, "report.run.options.confirm_rate is missing or of another kind");
        else if (!ProofSample.Confirmed(seed!, m_confirmable, confirmed).SequenceEqual(m_asked))
            ProofDocumentsValidator.Add(m_found, SAMPLE, $"the rows whose confirmation was asked are not those the report's seed chooses of the {m_confirmable.Count} that could be confirmed");
    }

    #endregion
}
