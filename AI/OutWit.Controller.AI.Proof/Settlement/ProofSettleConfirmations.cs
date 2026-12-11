using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;
using OutWit.Controller.AI.Proof.Plan;

namespace OutWit.Controller.AI.Proof.Settlement;

/// <summary>
/// What a run's confirmations came to, by the confirmation key: both rounds of each, ruled on once and kept as one
/// of the few results there are. A run of a million accepted items has as many keys, and a hundred bytes of each in
/// memory; what the machines said lies in the ledger's files.
/// </summary>
internal sealed class ProofSettleConfirmations
{
    #region Constants

    /// <summary>What a row says when nobody was asked: its challenge has no export two machines agreed on, or it has none itself.</summary>
    private static readonly ProofRowConfirmationData UNAVAILABLE = new() { Result = ProofRunWords.UNAVAILABLE };

    #endregion

    #region Fields

    private readonly Dictionary<ProofKeyBytes, (ProofRowConfirmationData Result, bool Bound)> m_results = [];

    private readonly Dictionary<(string Result, string Code, string SettledBy, int Copies, int Machines), ProofRowConfirmationData> m_kinds = [];

    private readonly HashSet<ProofKeyBytes> m_precheck = [];

    private readonly HashSet<ProofKeyBytes> m_lied = [];

    #endregion

    #region Constructors

    private ProofSettleConfirmations()
    {
    }

    #endregion

    #region Functions

    /// <summary>
    /// Reads the challenges' and the confirmations' records of a run, and counts what they say.
    /// </summary>
    /// <param name="ledger">The run's ledger, with every fan-out in it.</param>
    /// <param name="counts">Where they are counted.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The results.</returns>
    /// <exception cref="InvalidOperationException">The ledger's records cannot be used.</exception>
    /// <exception cref="IOException">A file could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<ProofSettleConfirmations> ReadAsync(ProofLedger ledger, ProofSettleCounts counts, ProofHostCall call)
    {
        using (var challenges = await ledger.ReadAsync(ProofFanOut.CHALLENGES).ConfigureAwait(false))
        {
            while (challenges.Next() is { } record)
            {
                call.Cancellation.ThrowIfCancellationRequested();
                counts.Add(ProofChallengeRuling.Of(record));
            }
        }

        // A confirmation that went out again has a record for each pair of blobs it was asked with.
        using var again = new ProofEntrySpool<ProofLedgerRecordData>(call.Folder);
        var places = new Dictionary<ProofKeyBytes, List<int>>();
        using (var records = await ledger.ReadAsync(ProofFanOut.RECONFIRMATIONS).ConfigureAwait(false))
        {
            while (records.Next() is { } record)
            {
                call.Cancellation.ThrowIfCancellationRequested();
                var key = ProofKeyBytes.Of(record.Key);
                if (!places.TryGetValue(key, out var pairs))
                    places[key] = pairs = [];

                pairs.Add(again.Count);
                again.Append(record);
            }
        }

        var confirmations = new ProofSettleConfirmations();
        using var first = await ledger.ReadAsync(ProofFanOut.CONFIRMATIONS).ConfigureAwait(false);
        while (first.Next() is { } record)
        {
            call.Cancellation.ThrowIfCancellationRequested();
            var key = ProofKeyBytes.Of(record.Key);
            var ruling = ProofConfirmRuling.Of(record, places.TryGetValue(key, out var pairs) ? [.. pairs.Select(again.Read)] : []);
            counts.Add(ruling);
            confirmations.Add(key, ruling);
        }

        return confirmations;
    }

    /// <summary>What became of a confirmation.</summary>
    /// <param name="key">Its key; null when an export has none.</param>
    /// <returns>The result, and whether the platform said the package of every answer it rests on.</returns>
    public (ProofRowConfirmationData Result, bool Bound) Of(string? key)
    {
        return key != null && m_results.TryGetValue(ProofKeyBytes.Of(key), out var found) ? found : (UNAVAILABLE, true);
    }

    /// <summary>Whether a machine's answer to a confirmation was a lie (<see cref="ProofConfirmRuling.Lies"/>).</summary>
    /// <param name="key">Its key.</param>
    /// <returns>True when one was.</returns>
    public bool HasLies(string key)
    {
        return m_lied.Contains(ProofKeyBytes.Of(key));
    }

    /// <summary>Whether a confirmation settled as a refusal two machines gave at the pre-check (<see cref="ProofConfirmRuling.IsRefusedAtPrecheck"/>).</summary>
    /// <param name="key">Its key.</param>
    /// <returns>True when it did.</returns>
    public bool IsRefusedAtPrecheck(string key)
    {
        return m_precheck.Contains(ProofKeyBytes.Of(key));
    }

    #endregion

    #region Tools

    private void Add(ProofKeyBytes key, ProofConfirmRuling ruling)
    {
        var result = ruling.Result;
        var kind = (result.Result, result.Code, result.SettledBy, result.Copies, result.Machines);
        if (!m_kinds.TryGetValue(kind, out var kept))
            m_kinds[kind] = kept = result;

        if (!m_results.TryAdd(key, (kept, ruling.Answers.TrueForAll(answer => answer.Copy.Bound))))
            throw new InvalidOperationException("The run's ledger holds one confirmation twice.");

        if (ruling.IsRefusedAtPrecheck)
            m_precheck.Add(key);

        if (ruling.Lies > 0)
            m_lied.Add(key);
    }

    #endregion
}
