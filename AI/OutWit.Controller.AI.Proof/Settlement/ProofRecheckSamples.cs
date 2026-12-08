using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// The two samples of re-checks of a run (<see cref="ProofSample"/>): of the rows that stood on one machine's word
/// before the re-checks, the accepted ones and the others apart, each drawn with the run's seed and its
/// <c>recheck_rate</c>. Told by the ledger alone, the same before the re-checks are in and after.
/// </summary>
internal sealed class ProofRecheckSamples
{
    #region Fields

    private readonly HashSet<int> m_sampled;

    private readonly HashSet<int> m_sampledAccepted;

    #endregion

    #region Constructors

    private ProofRecheckSamples(IReadOnlyList<int> sampled, IReadOnlyList<int> sampledAccepted)
    {
        Sampled = sampled;
        SampledAccepted = sampledAccepted;
        m_sampled = [.. sampled];
        m_sampledAccepted = [.. sampledAccepted];
    }

    #endregion

    #region Functions

    /// <summary>
    /// Draws the samples of a run.
    /// </summary>
    /// <param name="ledger">The run's ledger, with the repairs in it.</param>
    /// <param name="cancellation">The job's cancellation.</param>
    /// <param name="each">Told of every row's ruling as the samples are drawn; null: nobody is.</param>
    /// <returns>The samples.</returns>
    /// <exception cref="InvalidOperationException">The ledger's records cannot be used.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<ProofRecheckSamples> OfAsync(ProofLedger ledger, CancellationToken cancellation, Action<ProofRowRuling>? each = null)
    {
        var eligible = new List<int>();
        var accepted = new List<int>();
        using (var rulings = await ProofRowRulings.OpenAsync(ledger).ConfigureAwait(false))
        {
            while (rulings.Next() is { } ruling)
            {
                cancellation.ThrowIfCancellationRequested();
                each?.Invoke(ruling);
                if (ruling.IsEligible)
                    eligible.Add(ruling.Index);
                else if (ruling.IsEligibleAccepted)
                    accepted.Add(ruling.Index);
            }
        }

        var options = ledger.Data.Options;
        return new ProofRecheckSamples(ProofSample.Rechecked(ledger.Data.Seed, eligible, options.RecheckRate), ProofSample.RecheckedAccepted(ledger.Data.Seed, accepted, options.RecheckRate));
    }

    /// <summary>The sample that chose a row.</summary>
    /// <param name="index">The row's index.</param>
    /// <returns>The sample's purpose (<see cref="ProofSample.RECHECK"/>, <see cref="ProofSample.RECHECK_ACCEPTED"/>); empty when none did.</returns>
    public string Of(int index)
    {
        return m_sampled.Contains(index) ? ProofSample.RECHECK : m_sampledAccepted.Contains(index) ? ProofSample.RECHECK_ACCEPTED : "";
    }

    #endregion

    #region Properties

    /// <summary>The rows the sample of the rows that are no acceptance chose, in order.</summary>
    public IReadOnlyList<int> Sampled { get; }

    /// <summary>The rows the sample of the accepted rows chose, in order.</summary>
    public IReadOnlyList<int> SampledAccepted { get; }

    #endregion
}
