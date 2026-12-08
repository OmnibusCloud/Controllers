using System.Text.Json;
using OutWit.Controller.AI.Proof.Model.Settlement;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofDocumentsValidator;
using static OutWit.Controller.AI.Proof.Model.Writing.ProofJsonRead;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// The samples of a <c>check</c> run made again from the seed its report names (<see cref="ProofSample"/>): the rows
/// that were checked again are those the seed chooses of the rows that could be, the accepted ones and the others
/// apart, and with <c>confirm: sample</c> so are the accepted rows that were asked of other machines. A row re-checked
/// for an export another row shares is listed apart, and says so. A run whose samples are others was not drawn by
/// its seed.
/// <para>
/// What a row could be chosen as is what it stood on before the re-checks: a row a sample chose is listed, and so is
/// one re-checked for its export; a row three more machines were asked about has in the integrity document what it
/// stood on before; any other is as it was.
/// </para>
/// </summary>
internal sealed class ProofCheckSampleRules
{
    #region Fields

    private readonly List<ProofViolationData> m_found;

    private readonly JsonElement m_report;

    private readonly ProofCheckIntegrityRules m_disputes;

    private readonly List<int> m_sampled;

    private readonly List<int> m_sampledAccepted;

    private readonly HashSet<long> m_chosen;

    private readonly HashSet<long> m_chosenAccepted;

    private readonly HashSet<long> m_shared;

    private readonly List<int> m_eligible = [];

    private readonly List<int> m_eligibleAccepted = [];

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
        m_sampled = Indices(report, "sampled");
        m_sampledAccepted = Indices(report, "sampled_accepted");
        m_chosen = [.. m_sampled];
        m_chosenAccepted = [.. m_sampledAccepted];
        m_shared = [.. Indices(report, "shared_exports")];

        if (m_shared.Overlaps(m_chosen) || m_shared.Overlaps(m_chosenAccepted) || m_chosen.Overlaps(m_chosenAccepted))
            ProofDocumentsValidator.Add(found, SAMPLE, "a row is in more than one of report.check.sampled, sampled_accepted and shared_exports");
    }

    #endregion

    #region Functions

    /// <summary>Looks at the next row.</summary>
    /// <param name="row">The row.</param>
    /// <param name="position">Its place.</param>
    /// <param name="native">Whether it rests on a native evaluation.</param>
    public void Add(JsonElement row, long position, bool native)
    {
        var shared = m_shared.Contains(position);
        var sampled = m_chosen.Contains(position) || m_chosenAccepted.Contains(position);
        if (At(row, "recheck") is { ValueKind: JsonValueKind.Object } recheck)
        {
            if (!sampled && !shared)
                ProofDocumentsValidator.Add(m_found, REPORT_COUNTS, $"results[{position}] was re-checked and the report lists it neither as sampled nor for a shared export");
            else if (Text(recheck, "reason") != (shared ? ProofRunWords.SHARED_EXPORT : ProofRunWords.SAMPLE))
                ProofDocumentsValidator.Add(m_found, SAMPLE, $"results[{position}].recheck.reason is not why the report says it was re-checked");
        }

        // What it could be chosen as: what it stood on before the re-checks, which the lists say of the chosen ones.
        var verdict = Text(row, "verdict");
        var stood = sampled || shared ? null : Stood(position, verdict, Text(row, "settled_by"));
        if (m_chosen.Contains(position) || (stood != null && ProofSample.ELIGIBLE.Contains(stood)))
            m_eligible.Add((int)position);
        else if (m_chosenAccepted.Contains(position) || shared || stood == ProofResultWords.ACCEPTED)
            m_eligibleAccepted.Add((int)position);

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
        {
            ProofDocumentsValidator.Add(m_found, UNREADABLE, "report.run.options.recheck_rate is missing or of another kind");
        }
        else
        {
            if (!ProofSample.Rechecked(seed!, m_eligible, rate).SequenceEqual(m_sampled))
                ProofDocumentsValidator.Add(m_found, SAMPLE, $"report.check.sampled is not what its seed chooses of the {m_eligible.Count} rows that could be checked again");

            if (!ProofSample.RecheckedAccepted(seed!, m_eligibleAccepted, rate).SequenceEqual(m_sampledAccepted))
                ProofDocumentsValidator.Add(m_found, SAMPLE, $"report.check.sampled_accepted is not what its seed chooses of the {m_eligibleAccepted.Count} accepted rows that could be checked again");
        }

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

    #region Tools

    /// <summary>
    /// The verdict a row that no list names stood on, on one machine's word, before the re-checks: for a row three more
    /// machines were asked about what the integrity document says, for another its own when it rests on one machine;
    /// null for none.
    /// </summary>
    private string? Stood(long position, string? verdict, string? settledBy)
    {
        if (m_disputes.IsListed(position))
            return m_disputes.Before(position) is { Length: > 0 } before ? before : null;

        return settledBy == ProofRunWords.ONE_COPY ? verdict : null;
    }

    private static List<int> Indices(JsonElement report, string name)
    {
        return [.. Items(report, "check", name).Where(item => item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out _)).Select(item => item.GetInt32())];
    }

    #endregion
}
