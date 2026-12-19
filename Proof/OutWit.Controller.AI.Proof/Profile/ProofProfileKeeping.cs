namespace OutWit.Controller.AI.Proof.Profile;

/// <summary>
/// What a store keeps of replay profiles beside the <c>check</c> profile: at most <see cref="REPLAYS"/> of each of
/// their parts (a revision's release, a revision's compiled files of Mathlib), those used last; one that a running
/// job holds is never removed, whatever its age, and a part of a preparation counts among the ones kept. When a
/// preparation needs more disk than the volume has free, the replay parts nobody holds go first, the one used the
/// longest ago first, until the disk is enough.
/// </summary>
internal static class ProofProfileKeeping
{
    #region Constants

    /// <summary>How many replay profiles a store keeps beside the <c>check</c> profile.</summary>
    public const int REPLAYS = 2;

    #endregion

    #region Functions

    /// <summary>
    /// The replay parts to keep beside those a preparation holds: the ones used last, of each kind as many as leave
    /// <see cref="REPLAYS"/> with those it holds.
    /// </summary>
    /// <param name="store">The store.</param>
    /// <param name="held">The parts the preparation holds.</param>
    /// <returns>The folders of the parts to keep.</returns>
    public static IReadOnlyCollection<string> Replays(ProofProfileStore store, IReadOnlyCollection<ProofProfileHeld> held)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(held);

        var own = held.Select(part => part.Folder).ToHashSet(StringComparer.Ordinal);
        var taken = held.GroupBy(part => part.Record.Kind).ToDictionary(kind => kind.Key, kind => kind.Count());
        return Others(store)
            .Where(part => !own.Contains(part.Folder))
            .GroupBy(part => part.Kind)
            .SelectMany(kind => kind.OrderByDescending(part => part.Used).Take(Math.Max(0, REPLAYS - taken.GetValueOrDefault(kind.Key))))
            .Select(part => part.Folder)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Removes replay parts nobody holds, the one used the longest ago first, until a volume has the free bytes asked
    /// for, or none is left that may go.
    /// </summary>
    /// <param name="store">The store.</param>
    /// <param name="keep">The folders of the parts a preparation holds: never removed.</param>
    /// <param name="needed">The free bytes asked for.</param>
    /// <param name="free">The free bytes of the store's volume now; below 0 when the system does not say.</param>
    /// <returns>The names of the parts removed.</returns>
    public static IReadOnlyList<string> MakeRoom(ProofProfileStore store, IReadOnlyCollection<string> keep, long needed, Func<long> free)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(keep);
        ArgumentNullException.ThrowIfNull(free);

        var removed = new List<string>();
        foreach (var part in Others(store).Where(part => !keep.Contains(part.Folder)).OrderBy(part => part.Used))
        {
            var now = free();
            if (now < 0 || now >= needed)
                break;

            removed.AddRange(store.Remove([part.Folder]));
        }

        return removed;
    }

    /// <summary>
    /// The disk a store would give back to a preparation that needs the room: that of its replay parts.
    /// </summary>
    /// <param name="store">The store.</param>
    /// <returns>The bytes.</returns>
    public static long Returnable(ProofProfileStore store)
    {
        ArgumentNullException.ThrowIfNull(store);

        return store.Held().Where(part => part.Record.Kind is ProofProfilePartKind.Release or ProofProfilePartKind.Cache).Sum(part => part.List.Bytes);
    }

    #endregion

    #region Tools

    /// <summary>The parts of replay profiles the store holds: their folders, kinds, and when they were used last.</summary>
    private static List<(string Folder, ProofProfilePartKind Kind, DateTime Used)> Others(ProofProfileStore store)
    {
        var parts = new List<(string Folder, ProofProfilePartKind Kind, DateTime Used)>();
        foreach (var folder in store.Parts())
        {
            if (ProofProfileRecord.Read(folder) is { Kind: ProofProfilePartKind.Release or ProofProfilePartKind.Cache } record)
                parts.Add((folder, record.Kind, store.LastUsed(folder)));
        }

        return parts;
    }

    #endregion
}
