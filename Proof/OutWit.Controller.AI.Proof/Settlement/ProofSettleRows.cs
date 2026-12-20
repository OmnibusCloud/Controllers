using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Model.Writing;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The rows of a run's results, one by one as the set is read: each from what the set says of the item and what the
/// ledger says of the machines' answers to it, and from nothing else. A row that a fan-out was to ask more machines about
/// and that it never sent ends the settlement: such a run would say of itself that it looked where it did not.
/// </summary>
internal sealed class ProofSettleRows
{
    #region Constants

    /// <summary>Lean counts a thousand for each heartbeat an option names; the documents give heartbeats in the option's unit.</summary>
    private const long HEARTBEATS_UNIT = ProofIntakeBounds.HEARTBEATS_UNIT;

    #endregion

    #region Fields

    private readonly ProofAskedRows m_asked;

    private readonly ProofRecheckSamples m_samples;

    private readonly ProofSettleConfirmations m_confirmations;

    private readonly ProofSettleCounts m_counts;

    private readonly ProofConfirmPolicy m_policy;

    private readonly bool m_reviews;

    #endregion

    #region Constructors

    /// <summary>Makes the rows of a run.</summary>
    /// <param name="options">The run's options, resolved.</param>
    /// <param name="asked">The rows whose confirmation was asked for.</param>
    /// <param name="samples">The samples of the re-checks.</param>
    /// <param name="confirmations">What the confirmations came to.</param>
    /// <param name="counts">Where the rows' answers are counted.</param>
    public ProofSettleRows(ProofCheckOptionsData options, ProofAskedRows asked, ProofRecheckSamples samples, ProofSettleConfirmations confirmations, ProofSettleCounts counts)
    {
        m_asked = asked;
        m_samples = samples;
        m_confirmations = confirmations;
        m_counts = counts;
        m_policy = ProofConfirmPolicy.Of(options.PermittedAxioms, options.AllowNative);
        m_reviews = options.Confirm != ProofConfirm.Sample;
    }

    #endregion

    #region Functions

    /// <summary>The row of an item that was sent.</summary>
    /// <param name="row">The item as the set has it.</param>
    /// <param name="ruling">What the machines said of it.</param>
    /// <returns>What the row is written from.</returns>
    /// <exception cref="InvalidOperationException">A fan-out of the run was to send the item and did not.</exception>
    public ProofResultsRowData Taken(ProofItemSetRow row, ProofRowRuling ruling)
    {
        var state = ruling.State();
        state.Expected = row.Expected;

        // A row re-checked that no sample chose was re-checked for the export it shares with another.
        var sample = m_samples.Of(row.Index);
        var confirmation = ConfirmationOf(row, ruling);
        if (Missed(ruling, sample, confirmation) is { } missed)
            throw new InvalidOperationException($"The run cannot be settled: row {row.Index} was to be sent in '{missed.Word}' and was not. The packages the plan made did not reach the script's fan-out.");

        var settled = ProofRowSettlement.Settle(state);
        m_counts.Add(ruling, settled, confirmation != null && m_confirmations.HasLies(confirmation));
        if (settled.Verdict == ProofResultWords.ACCEPTED)
            Confirm(state, row, ruling.Exports(settled));

        return new ProofResultsRowData
        {
            Index = row.Index,
            Id = row.Id,
            Tags = row.Tags,
            Sample = sample,
            SharedExport = ruling.Recheck != null && sample.Length == 0,
            State = state,
            Answer = Answer(ruling.RowOf(settled))
        };
    }

    /// <summary>The row of an item the set's reader refused: it was never sent.</summary>
    /// <param name="row">The refused row.</param>
    /// <returns>What the row is written from.</returns>
    public static ProofResultsRowData Refused(ProofItemSetRow row)
    {
        return new ProofResultsRowData
        {
            Index = row.Index,
            Id = row.Id,
            Tags = row.Tags,
            State = new ProofRowStateData { Status = ProofRunWords.REFUSED, Code = row.Refusal!.Code, Expected = row.Expected },
            Refusal = row.Refusal
        };
    }

    #endregion

    #region Tools

    private void Confirm(ProofRowStateData state, ProofItemSetRow row, IReadOnlyList<ProofExportBlobData> exports)
    {
        // Without an export, or with one that rests on a native evaluation, there is nothing a machine could be asked.
        if (exports.Count > 0 && !m_asked.IsAsked(row.Index))
        {
            state.Confirmation = new ProofRowConfirmationData { Result = ProofRunWords.NOT_ASKED };
            return;
        }

        (state.Confirmation, var bound) = m_confirmations.Of(exports.Count == 0 ? null : m_policy.ConfirmationKey(row.Key!, exports[0].Sha256));
        if (!bound)
            state.Binding = ProofRunWords.UNBOUND;
    }

    /// <summary>
    /// The key of the confirmation the row was asked about: that of the export its answer had once the third opinions were
    /// in, before any review; null when it was asked about none.
    /// </summary>
    private string? ConfirmationOf(ProofItemSetRow row, ProofRowRuling ruling)
    {
        var before = ruling.WithoutReview();
        var exports = before.Exports(ProofRowSettlement.Settle(before.State()));
        return exports.Count > 0 && m_asked.IsAsked(row.Index) ? m_policy.ConfirmationKey(row.Key!, exports[0].Sha256) : null;
    }

    /// <summary>The fan-out that was to send the item, by what the ledger says of it, and has no record of it; null: none.</summary>
    private ProofFanOut? Missed(ProofRowRuling ruling, string sample, string? confirmation)
    {
        if (ruling.NeedsRepair && ruling.Repair == null)
            return ProofFanOut.REPAIRS;

        if (sample.Length > 0 && ruling.Recheck == null)
            return ProofFanOut.RECHECKS;

        // A review is a cause of its own, and no dispute's: what the disputes were chosen by is the ruling before it.
        if (ruling.WithoutReview().Cause != null && ruling.Dispute == null)
            return ProofFanOut.DISPUTES;

        return m_reviews && ruling.Review == null && confirmation != null && m_confirmations.IsRefusedAtPrecheck(confirmation) ? ProofFanOut.REVIEWS : null;
    }

    private static ProofResultData? Answer(ProofCheckRowData? row)
    {
        var answer = row?.Row.Clone();
        if (answer?.Heartbeats is { } heartbeats)
            answer.Heartbeats = (heartbeats + HEARTBEATS_UNIT - 1) / HEARTBEATS_UNIT;

        return answer;
    }

    #endregion
}
