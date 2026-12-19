using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What the integrity document counts beside the rows: how often machines were compared and agreed, the lies, the
/// repairs and the disputes, over the items, the challenges' exports and the confirmations alike; and what the
/// fan-outs themselves came to. Counts by word and by index: nothing that tells two machines apart.
/// </summary>
internal sealed class ProofSettleCounts
{
    #region Fields

    private readonly Dictionary<string, int> m_repairs = new(StringComparer.Ordinal);

    private readonly Dictionary<string, int> m_causes = new(StringComparer.Ordinal);

    private readonly List<ProofDisputeData> m_disputes = [];

    private int m_compared;

    private int m_agreements;

    private int m_disagreements;

    private int m_lies;

    private int m_items;

    private bool m_exports;

    #endregion

    #region Functions

    /// <summary>Counts an item.</summary>
    /// <param name="ruling">What the machines said of it.</param>
    /// <param name="settled">What its row settled to.</param>
    /// <param name="confirmationLied">Whether a machine lied in the confirmation of its export; its lies are counted with the confirmation's.</param>
    public void Add(ProofRowRuling ruling, ProofRowSettlementData settled, bool confirmationLied = false)
    {
        // Either side of the budget is neither an agreement nor a disagreement: the report has the flips.
        var keys = ruling.Answers.Select(answer => answer.Key).Distinct().ToList();
        var contradicted = keys.Exists(key => keys.Exists(key.IsLieAgainst));
        Compare(ruling.Answers.Count, !contradicted && !keys.Exists(key => key.IsFlip(keys[0])), contradicted);

        var lies = ruling.Lies(settled);
        m_lies += lies;
        m_items += lies > 0 || confirmationLied ? 1 : 0;

        if (ruling.NeedsRepair)
            Count(m_repairs, ruling.RepairReason);

        // A row three machines were asked about twice, before the confirmations and in the reviews, is one dispute: the last.
        if (ruling.Last is not { } last)
            return;

        var cause = ruling.Cause ?? throw new InvalidOperationException($"The run's ledger has a third opinion of row {ruling.Index}, which none was to be asked for.");
        Count(m_causes, cause);
        m_disputes.Add(new ProofDisputeData { Index = ruling.Index, Cause = cause, Outcome = last.Dispute().Dispute, Copies = ruling.Answers.Count, Before = ruling.Before });
    }

    /// <summary>Counts a challenge's export.</summary>
    /// <param name="ruling">What the machines said of it.</param>
    public void Add(ProofChallengeRuling ruling)
    {
        Compare(ruling.Answers.Count, !ruling.IsDisagreed, ruling.IsDisagreed);
        m_lies += ruling.Lies;
        m_exports |= ruling.IsDisagreed;
    }

    /// <summary>Counts a confirmation.</summary>
    /// <param name="ruling">What the machines said of it.</param>
    public void Add(ProofConfirmRuling ruling)
    {
        var contradicted = ruling.Answers.Exists(answer => answer.Answer != ruling.Answers[0].Answer);
        Compare(ruling.Answers.Count, !contradicted, contradicted);
        m_lies += ruling.Lies;
    }

    /// <summary>The integrity document's part that does not follow from the rows.</summary>
    /// <param name="sections">The run's fan-outs, as they were taken in.</param>
    /// <returns>What it is written from.</returns>
    public ProofIntegrityData Of(IReadOnlyList<ProofLedgerSectionData> sections)
    {
        return new ProofIntegrityData
        {
            CopiesMade = sections.Sum(section => section.Rows),
            Compared = m_compared,
            Agreements = m_agreements,
            Disagreements = m_disagreements,
            DisputeCauses = Ordered(m_causes, ProofRunWords.DISPUTE_CAUSES),
            Lies = m_lies,
            WithLies = m_items,
            ExecutionFailures = Total(sections, section => section.Failures, ProofResultWords.EXECUTIONS),
            RepairsByReason = Ordered(m_repairs, ProofRunRefusals.NO_RESULT_CODES),
            Rejected = Total(sections, section => section.Rejected, ProofRunRefusals.RESULTS_REFUSED),
            NodeFaults = Total(sections, section => section.Faults, ProofResultWords.NODE_FAULTS),
            ResultsBound = sections.Sum(section => section.Bound),
            ResultsUnbound = sections.Sum(section => section.Results - section.Bound),
            ChallengeExportsDisagree = m_exports,
            FanOuts = [.. sections.Select(FanOut)],
            Disputes = m_disputes
        };
    }

    #endregion

    #region Tools

    private void Compare(int answers, bool agreed, bool contradicted)
    {
        if (answers < ProofRowSettlement.MACHINES)
            return;

        m_compared++;
        m_agreements += agreed ? 1 : 0;
        m_disagreements += contradicted ? 1 : 0;
    }

    private static ProofFanOutData FanOut(ProofLedgerSectionData section)
    {
        var fanOut = ProofFanOut.Of(section.Word)!;
        return new ProofFanOutData
        {
            Round = fanOut.Round,
            Packages = section.Packages,
            Copies = fanOut.Copies,
            Selected = section.Packages,
            Complete = section.Complete,
            Unanswered = section.Unanswered
        };
    }

    private static List<ProofCountData> Total(IReadOnlyList<ProofLedgerSectionData> sections, Func<ProofLedgerSectionData, List<ProofCountData>> counts, IReadOnlyList<string> words)
    {
        var total = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var count in sections.SelectMany(counts))
            total[count.Name] = total.GetValueOrDefault(count.Name) + count.Count;

        return Ordered(total, words);
    }

    private static List<ProofCountData> Ordered(Dictionary<string, int> counts, IReadOnlyList<string> words)
    {
        return [.. words.Where(counts.ContainsKey).Select(word => ProofCountData.Of(word, counts[word]))];
    }

    private static void Count(Dictionary<string, int> counts, string word)
    {
        counts[word] = counts.GetValueOrDefault(word) + 1;
    }

    #endregion
}
