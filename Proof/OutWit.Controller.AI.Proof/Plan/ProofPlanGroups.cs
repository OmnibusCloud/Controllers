namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// How the confirmations are cut into packages: those of one challenge stand together, because a machine reads the
/// challenge's export once for all of them. Every entry brings a machine tens of megabytes, so a package holds far
/// fewer than one of items: a small machine is done with it in minutes, and one that is lost costs little. Every
/// package of them goes to two or three machines, so they are cut as small as copied packages are
/// (<see cref="ProofPlanPackages"/>): a package holds at most as many as the largest package of that cut would, and
/// never more than <see cref="MAX_CONFIRMATIONS"/>.
/// </summary>
internal static class ProofPlanGroups
{
    #region Constants

    /// <summary>The most confirmations of a package.</summary>
    public const int MAX_CONFIRMATIONS = 64;

    #endregion

    #region Functions

    /// <summary>
    /// Cuts the entries of a fan-out of confirmations, at most <see cref="Most"/> a package.
    /// </summary>
    /// <param name="groups">The group of every entry, equal ones beside each other.</param>
    /// <param name="copies">How many machines each package goes to.</param>
    /// <returns>Where each package begins among the entries, and how many it holds; every entry is in one.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The copies are below 1.</exception>
    public static IReadOnlyList<(int Start, int Count)> Cut(IReadOnlyList<int> groups, int copies)
    {
        return CutAt(groups, Most(groups.Count, copies));
    }

    /// <summary>
    /// The most entries of a package of confirmations: as many as the largest package of a copied cut of that many
    /// entries holds (<see cref="ProofPlanPackages.Of(int, int)"/>), and never more than <see cref="MAX_CONFIRMATIONS"/>.
    /// </summary>
    /// <param name="entries">How many entries the fan-out sends.</param>
    /// <param name="copies">How many machines each package goes to.</param>
    /// <returns>The most; 1 without an entry.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The entries are below 0, or the copies below 1.</exception>
    public static int Most(int entries, int copies)
    {
        return Math.Clamp(ProofPlanPackages.Of(entries, copies).Largest, 1, MAX_CONFIRMATIONS);
    }

    /// <summary>
    /// Cuts entries that stand by their groups: a group goes whole into the package being filled when it fits there,
    /// else begins the next one; a group larger than a package is cut.
    /// </summary>
    /// <param name="groups">The group of every entry, equal ones beside each other.</param>
    /// <param name="most">The most entries of a package.</param>
    /// <returns>Where each package begins among the entries, and how many it holds; every entry is in one.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The most is below 1.</exception>
    internal static IReadOnlyList<(int Start, int Count)> CutAt(IReadOnlyList<int> groups, int most)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(most, 1);
        var packages = new List<(int Start, int Count)>();
        var start = 0;
        for (var group = 0; group < groups.Count;)
        {
            var end = group;
            while (end < groups.Count && groups[end] == groups[group])
                end++;

            if (end - start > most && group > start)
            {
                packages.Add((start, group - start));
                start = group;
            }

            for (; end - start > most; start += most)
                packages.Add((start, most));

            group = end;
        }

        if (start < groups.Count)
            packages.Add((start, groups.Count - start));

        return packages;
    }

    #endregion
}
