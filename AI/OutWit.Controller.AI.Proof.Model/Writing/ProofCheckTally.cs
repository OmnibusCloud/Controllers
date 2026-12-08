using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Model.Writing;

/// <summary>
/// What the report and the integrity document of a <c>check</c> run count, counted as the rows of
/// the results are written (<see cref="ProofResultsWriter"/>): the same settled rows, so the
/// documents cannot count otherwise than the results say. Bounded by the set: a few numbers a row
/// (its index when it was sampled or flipped, its heartbeats), never a text of the item.
/// </summary>
public sealed class ProofCheckTally
{
    #region Fields

    private readonly Dictionary<string, int> m_refusedByCode = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> m_statuses = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> m_verdicts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> m_executions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> m_counted = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> m_confirmations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> m_rechecks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> m_assurance = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> m_errorKinds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> m_expected = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> m_disputeOutcomes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> m_noResultByCode = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (List<string> Axioms, int Count)> m_axiomSets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<long>> m_heartbeats = new(StringComparer.Ordinal);
    private readonly List<int> m_sampled = [];

    private readonly List<int> m_sampledAccepted = [];

    private readonly List<int> m_shared = [];
    private readonly List<int> m_flips = [];

    private int m_bound;
    private int m_unbound;

    #endregion

    #region Functions

    /// <summary>Counts a row as it was written.</summary>
    /// <param name="row">The row's data.</param>
    /// <param name="settled">What its state settled to.</param>
    /// <param name="axioms">The axioms the row wrote.</param>
    /// <param name="heartbeats">The heartbeats the row wrote; null when it wrote none.</param>
    internal void Add(ProofResultsRowData row, ProofRowSettlementData settled, IReadOnlyList<string> axioms, long? heartbeats)
    {
        Rows++;
        Count(m_statuses, settled.Status);
        Count(m_verdicts, settled.Verdict);
        Count(m_executions, settled.Execution);
        Count(m_counted, settled.Counted);
        Count(m_confirmations, settled.ConfirmationResult);
        Count(m_assurance, settled.Assurance);
        Count(m_expected, settled.ExpectedAgreement);

        if (settled.Status == ProofRunWords.REFUSED)
        {
            Refused++;
            Count(m_refusedByCode, settled.Code);
            Truncated = settled.Code is ProofRunRefusals.TOO_MANY_ITEMS or ProofRunRefusals.SET_TOO_LARGE;
        }

        if (settled.RecheckResult is { } recheck)
            Count(m_rechecks, recheck);

        if (row.Sample == ProofSample.RECHECK)
            m_sampled.Add(row.Index);
        else if (row.Sample == ProofSample.RECHECK_ACCEPTED)
            m_sampledAccepted.Add(row.Index);

        if (row.SharedExport)
            m_shared.Add(row.Index);

        if (settled.Flip)
            m_flips.Add(row.Index);

        if (settled.Status == ProofRunWords.OK && !string.IsNullOrEmpty(row.Answer?.ErrorKind))
            Count(m_errorKinds, row.Answer!.ErrorKind);

        if (heartbeats is { } measured)
            Heartbeats(settled.Path).Add(measured);

        CountSettlement(row, settled, axioms);
    }

    /// <summary>The heartbeats of the rows of one path, in the order they were counted.</summary>
    /// <param name="path"><c>pool</c> or <c>fresh</c>.</param>
    /// <returns>The heartbeats; empty for a path no row took.</returns>
    public IReadOnlyList<long> HeartbeatsOf(string path)
    {
        return m_heartbeats.TryGetValue(path, out var values) ? values : [];
    }

    #endregion

    #region Tools

    private void CountSettlement(ProofResultsRowData row, ProofRowSettlementData settled, IReadOnlyList<string> axioms)
    {
        switch (row.State.Binding)
        {
            case ProofRunWords.BOUND when settled.Status != ProofRunWords.REFUSED:
                m_bound++;
                break;
            case ProofRunWords.UNBOUND when settled.Status != ProofRunWords.REFUSED:
                m_unbound++;
                break;
        }

        if (settled.Status == ProofRunWords.OK && settled.SettledBy == ProofRunWords.ONE_COPY)
            OneCopy++;

        // A row three more machines did not settle can still keep the answer it had: the round is counted by its own outcome.
        if (settled.Status == ProofRunWords.DISPUTED)
            Count(m_disputeOutcomes, settled.Code);
        else if (settled.Status == ProofRunWords.OK && row.State.Dispute?.Dispute is { Length: > 0 } outcome)
            Count(m_disputeOutcomes, outcome);

        if (settled.Status == ProofRunWords.NO_RESULT)
            Count(m_noResultByCode, settled.Code);

        if (settled.Verdict == ProofResultWords.ACCEPTED)
        {
            var key = string.Join('\n', axioms);
            m_axiomSets[key] = m_axiomSets.TryGetValue(key, out var set) ? (set.Axioms, set.Count + 1) : ([.. axioms], 1);

            if (settled.ConfirmationResult != ProofRunWords.CONFIRMED)
                FullyConfirmed = false;

            // A native row is asked of nobody: that is what its run allowed, not a machine that is missing.
            if (axioms.Any(ProofAxioms.IsNative))
                NativeAccepted = true;
            else if (settled.ConfirmationResult != ProofRunWords.NOT_ASKED && settled.ConfirmationMachines < ProofRowSettlement.MACHINES)
                MachinesBelowTwo = true;
        }

        if (settled.Alarms.Contains(ProofRunWords.ACCEPTED_CONFIRMATION_REFUSED))
            AcceptedConfirmationRefused = true;

        if (settled.Status == ProofRunWords.DISPUTED || settled.ConfirmationResult == ProofRunWords.DISPUTED)
            Disputes = true;
    }

    private List<long> Heartbeats(string path)
    {
        if (!m_heartbeats.TryGetValue(path, out var values))
            m_heartbeats[path] = values = [];

        return values;
    }

    private static void Count(Dictionary<string, int> counts, string word)
    {
        counts[word] = counts.GetValueOrDefault(word) + 1;
    }

    #endregion

    #region Properties

    /// <summary>The rows written.</summary>
    public int Rows { get; private set; }

    /// <summary>The rows the set refused.</summary>
    public int Refused { get; private set; }

    /// <summary>The rows the set took.</summary>
    public int Taken => Rows - Refused;

    /// <summary>Whether the set was cut at a limit: its last row is the refusal that crossed it.</summary>
    public bool Truncated { get; private set; }

    /// <summary>The refused rows by code.</summary>
    public IReadOnlyDictionary<string, int> RefusedByCode => m_refusedByCode;

    /// <summary>The rows by status.</summary>
    public IReadOnlyDictionary<string, int> Statuses => m_statuses;

    /// <summary>The rows by verdict.</summary>
    public IReadOnlyDictionary<string, int> Verdicts => m_verdicts;

    /// <summary>The rows by execution.</summary>
    public IReadOnlyDictionary<string, int> Executions => m_executions;

    /// <summary>The rows by what a metric counts of them.</summary>
    public IReadOnlyDictionary<string, int> Counted => m_counted;

    /// <summary>The rows by their confirmation's result.</summary>
    public IReadOnlyDictionary<string, int> Confirmations => m_confirmations;

    /// <summary>The re-checked rows by the re-check's result.</summary>
    public IReadOnlyDictionary<string, int> Rechecks => m_rechecks;

    /// <summary>The rows by assurance.</summary>
    public IReadOnlyDictionary<string, int> Assurance => m_assurance;

    /// <summary>The answered rows with a first error, by its class.</summary>
    public IReadOnlyDictionary<string, int> ErrorKinds => m_errorKinds;

    /// <summary>The rows by their verdict's agreement with their label.</summary>
    public IReadOnlyDictionary<string, int> Expected => m_expected;

    /// <summary>The rows that went to a dispute round, by its outcome.</summary>
    public IReadOnlyDictionary<string, int> DisputeOutcomes => m_disputeOutcomes;

    /// <summary>The rows without a result, by what the nodes said last.</summary>
    public IReadOnlyDictionary<string, int> NoResultByCode => m_noResultByCode;

    /// <summary>Each set of axioms among the accepted rows, with its count, in the order first met.</summary>
    public IEnumerable<(IReadOnlyList<string> Axioms, int Count)> AxiomSets => m_axiomSets.Values.Select(set => ((IReadOnlyList<string>)set.Axioms, set.Count));

    /// <summary>The indices the sample of re-checks of the rows that are no acceptance chose, in order.</summary>
    public IReadOnlyList<int> Sampled => m_sampled;

    /// <summary>The indices the sample of re-checks of the accepted rows chose, in order.</summary>
    public IReadOnlyList<int> SampledAccepted => m_sampledAccepted;

    /// <summary>The indices of the accepted rows re-checked because another row's settled export is theirs, beside the samples, in order.</summary>
    public IReadOnlyList<int> SharedExports => m_shared;

    /// <summary>The indices of the rows whose answers fell on either side of the budget.</summary>
    public IReadOnlyList<int> Flips => m_flips;

    /// <summary>The answered rows whose answer rests on one machine.</summary>
    public int OneCopy { get; private set; }

    /// <summary>Whether every accepted row was confirmed (true when none was accepted).</summary>
    public bool FullyConfirmed { get; private set; } = true;

    /// <summary>Whether an accepted row that is to be confirmed rests on fewer than two machines; a row that rests on a native evaluation is never to be.</summary>
    public bool MachinesBelowTwo { get; private set; }

    /// <summary>Whether an accepted row rests on a native evaluation.</summary>
    public bool NativeAccepted { get; private set; }

    /// <summary>Whether a row is accepted with its confirmation refused.</summary>
    public bool AcceptedConfirmationRefused { get; private set; }

    /// <summary>Whether a row, or a confirmation, is disputed.</summary>
    public bool Disputes { get; private set; }

    /// <summary>
    /// How the answered rows were bound: <c>bound</c> or <c>unbound</c> when all were alike,
    /// <c>mixed</c> when they were not, <c>none</c> when no row was answered.
    /// </summary>
    public string Binding => (m_bound, m_unbound) switch
    {
        (0, 0) => ProofRunWords.NONE,
        (_, 0) => ProofRunWords.BOUND,
        (0, _) => ProofRunWords.UNBOUND,
        _ => ProofRunWords.MIXED
    };

    #endregion
}
