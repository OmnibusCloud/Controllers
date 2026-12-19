using OutWit.Controller.AI.Proof.Adapters;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Ledger;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.ItemSet;
using OutWit.Controller.AI.Proof.Model.Lang;
using OutWit.Controller.AI.Proof.Settlement;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// The confirmations of a run, and those that go out once more.
/// <list type="bullet">
/// <item><b>First</b>, one entry a confirmation key: rows that returned the same export for the same challenge share
/// one. It is asked with the blobs of the first of them and of the first of the machines that agreed on the
/// challenge's export; a challenge without an agreed export has none.</item>
/// <item><b>Once more</b>, the keys two machines did not settle. Where a machine could not take the two blobs, others
/// of the same two exports are sent (<see cref="Pairs"/>); else the same two again.</item>
/// </list>
/// The entries of one challenge stand together in the packages, which are cut as small as the copies of a package ask
/// (<see cref="ProofPlanGroups"/>). An entry's index is its place in the plan.
/// </summary>
internal sealed class ProofPlanConfirmations : IDisposable
{
    #region Constants

    /// <summary>
    /// The blobs of either export a confirmation is asked with, at the most: a machine that returned the export gave one of
    /// them, so one machine's broken blob leaves another.
    /// </summary>
    public const int MAX_BLOBS = 2;

    #endregion

    #region Fields

    private readonly ProofLedger m_ledger;

    private readonly ProofHostCall m_call;

    private readonly ProofConfirmPolicy m_policy;

    private readonly ProofEntrySpool<ProofLedgerRecordData> m_challenges;

    private readonly Dictionary<ProofKeyBytes, int> m_places = [];

    private readonly ProofEntrySpool<ProofConfirmEntryData> m_entries;

    private readonly List<int> m_groups = [];

    #endregion

    #region Constructors

    private ProofPlanConfirmations(ProofLedger ledger, ProofHostCall call)
    {
        m_ledger = ledger;
        m_call = call;
        m_policy = ProofConfirmPolicy.Of(ledger.Data.Options.PermittedAxioms, ledger.Data.Options.AllowNative);
        m_challenges = new ProofEntrySpool<ProofLedgerRecordData>(call.Folder);
        m_entries = new ProofEntrySpool<ProofConfirmEntryData>(call.Folder);
    }

    #endregion

    #region Functions

    /// <summary>Makes the packages of the confirmations.</summary>
    /// <param name="ledger">The run's ledger, with the challenges in it.</param>
    /// <param name="fanOut">The confirmations, or those that go out once more.</param>
    /// <param name="call">What the activity works with.</param>
    /// <returns>The packages; none when nothing is to be confirmed.</returns>
    /// <exception cref="InvalidOperationException">The ledger is not of this set, or its records cannot be used.</exception>
    /// <exception cref="IOException">A file could not be read or written.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public static async Task<IReadOnlyList<ProofBatchData>> RunAsync(ProofLedger ledger, ProofFanOut fanOut, ProofHostCall call)
    {
        using var plan = new ProofPlanConfirmations(ledger, call);
        await plan.ChallengesAsync().ConfigureAwait(false);
        await (fanOut == ProofFanOut.CONFIRMATIONS ? plan.FirstAsync() : plan.AgainAsync()).ConfigureAwait(false);
        return await plan.PublishAsync(fanOut).ConfigureAwait(false);
    }

    #endregion

    #region Tools

    /// <summary>The challenges with an agreed export: the copies that made it lie in a file, their places by the key in memory.</summary>
    private async Task ChallengesAsync()
    {
        using var rulings = await ProofChallengeRulings.OpenAsync(m_ledger).ConfigureAwait(false);
        while (rulings.Next() is var (index, ruling))
        {
            if (ruling.Agreed.Count == 0)
                continue;

            m_places.Add(ProofKeyBytes.Of(ruling.Key), m_challenges.Count);
            m_challenges.Append(new ProofLedgerRecordData { Index = index, Key = ruling.Key, Copies = [.. ruling.Agreed] });
        }
    }

    private async Task FirstAsync()
    {
        if (m_places.Count == 0)
            return;

        var keys = new HashSet<ProofKeyBytes>();
        await ProofAskedRows.ReadAsync(m_ledger, m_call.Blobs, m_call.Cancellation, (row, exports) =>
        {
            if (!m_places.TryGetValue(ProofKeyBytes.Of(row.Key!), out var place) || m_policy.ConfirmationKey(row.Key!, exports[0].Sha256) is not { } key || !keys.Add(ProofKeyBytes.Of(key)))
                return;

            Add(place, new ProofConfirmEntryData
            {
                Key = key,
                ChallengeKey = row.Key!,
                ChallengeExportKey = m_policy.ChallengeExportKey(row.Key!),
                Theorem = Theorem(row),
                Solution = exports[0],
                Challenge = ExportsOf(place)[0]
            });
        }).ConfigureAwait(false);
    }

    private async Task AgainAsync()
    {
        var others = new Dictionary<ProofKeyBytes, (ProofConfirmEntryData Asked, List<ProofExportBlobData> Solutions)>();
        using (var records = await m_ledger.ReadAsync(ProofFanOut.CONFIRMATIONS).ConfigureAwait(false))
        {
            while (records.Next() is { } record)
            {
                m_call.Cancellation.ThrowIfCancellationRequested();
                var ruling = ProofConfirmRuling.Of(record, []);
                if (ruling.IsOpen && ruling.Records)
                    others.Add(ProofKeyBytes.Of(record.Key), (record.Asked!, [record.Asked!.Solution]));
                else if (ruling.IsOpen)
                    Add(Place(record.Asked!), record.Asked!);
            }
        }

        if (others.Count == 0)
            return;

        await ProofAskedRows.ReadAsync(m_ledger, m_call.Blobs, m_call.Cancellation, (row, exports) =>
        {
            if (others.TryGetValue(ProofKeyBytes.Of(m_policy.ConfirmationKey(row.Key!, exports[0].Sha256)), out var key))
                key.Solutions.AddRange(exports.Where(export => key.Solutions.TrueForAll(other => other.BlobId != export.BlobId)).Take(MAX_BLOBS - key.Solutions.Count));
        }).ConfigureAwait(false);

        foreach (var (asked, solutions) in others.Values)
        {
            foreach (var (solution, challenge) in Pairs(solutions, ExportsOf(Place(asked))))
            {
                var entry = asked.Clone();
                entry.Solution = solution;
                entry.Challenge = challenge;
                Add(Place(asked), entry);
            }
        }
    }

    /// <summary>
    /// The pairs of blobs a confirmation is asked with once the first pair could not be taken: every other pair of the
    /// first two blobs of either export, so that whichever one of each is broken, and one machine can have returned one of
    /// each, a pair of sound ones is asked; the first pair again when there is no other blob.
    /// </summary>
    /// <param name="solutions">The blobs of the item's export, the one asked with first.</param>
    /// <param name="challenges">The blobs of the challenge's export, the one asked with first.</param>
    /// <returns>The pairs.</returns>
    internal static IReadOnlyList<(ProofExportBlobData Solution, ProofExportBlobData Challenge)> Pairs(IReadOnlyList<ProofExportBlobData> solutions, IReadOnlyList<ProofExportBlobData> challenges)
    {
        var pairs = solutions.Take(MAX_BLOBS).SelectMany(_ => challenges.Take(MAX_BLOBS), (solution, challenge) => (solution, challenge)).ToList();
        return pairs.Count == 1 ? pairs : [.. pairs.Skip(1).Reverse()];
    }

    private void Add(int place, ProofConfirmEntryData entry)
    {
        m_groups.Add(place);
        m_entries.Append(entry);
    }

    private async Task<IReadOnlyList<ProofBatchData>> PublishAsync(ProofFanOut fanOut)
    {
        // By challenge, in the order of the challenges' plan; within one in the order they were met.
        var order = Enumerable.Range(0, m_entries.Count).OrderBy(entry => m_groups[entry]).ToList();
        var cut = ProofPlanGroups.Cut([.. order.Select(entry => m_groups[entry])], fanOut.Copies);
        var packages = new List<ProofBatchData>(cut.Count);
        foreach (var (start, count) in cut)
        {
            m_call.Cancellation.ThrowIfCancellationRequested();
            var entries = Enumerable.Range(start, count).Select(place =>
            {
                var entry = m_entries.Read(order[place]);
                entry.Index = place;
                return entry;
            }).ToList();

            packages.Add(await ProofPackages.PublishAsync(m_call.Blobs, m_call.Folder, fanOut.Entries, fanOut.Verification, entries, entry => entry.Index, m_ledger.Data.Options).ConfigureAwait(false));
        }

        return packages;
    }

    private int Place(ProofConfirmEntryData asked)
    {
        return m_places[ProofKeyBytes.Of(asked.ChallengeKey)];
    }

    private IReadOnlyList<ProofExportBlobData> ExportsOf(int place)
    {
        return [.. m_challenges.Read(place).Copies.Select(copy => copy.Challenge!.Export!)];
    }

    /// <summary>The theorem of a taken item: its challenge declares exactly one.</summary>
    private static string Theorem(ProofItemSetRow row)
    {
        return ProofLangSanitizer.Challenge(row.Item!.Challenge).Value!.Name;
    }

    #endregion

    #region IDisposable

    /// <summary>Removes the working files.</summary>
    public void Dispose()
    {
        m_challenges.Dispose();
        m_entries.Dispose();
    }

    #endregion
}
