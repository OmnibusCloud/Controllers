namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// How the confirmations are cut into packages: those of one challenge stand together, because a machine reads the
/// challenge's export once for all of them. Every entry brings a machine tens of megabytes, so a package holds far
/// fewer than one of items: a small machine is done with it in minutes, and one that is lost costs little.
/// </summary>
internal static class ProofPlanGroups
{
    #region Constants

    /// <summary>The most confirmations of a package.</summary>
    public const int MAX_CONFIRMATIONS = 64;

    #endregion

    #region Functions

    /// <summary>
    /// Cuts entries that stand by their groups: a group goes whole into the package being filled when it fits there,
    /// else begins the next one; a group larger than a package is cut.
    /// </summary>
    /// <param name="groups">The group of every entry, equal ones beside each other.</param>
    /// <returns>Where each package begins among the entries, and how many it holds; every entry is in one.</returns>
    public static IReadOnlyList<(int Start, int Count)> Cut(IReadOnlyList<int> groups)
    {
        var packages = new List<(int Start, int Count)>();
        var start = 0;
        for (var group = 0; group < groups.Count;)
        {
            var end = group;
            while (end < groups.Count && groups[end] == groups[group])
                end++;

            if (end - start > MAX_CONFIRMATIONS && group > start)
            {
                packages.Add((start, group - start));
                start = group;
            }

            for (; end - start > MAX_CONFIRMATIONS; start += MAX_CONFIRMATIONS)
                packages.Add((start, MAX_CONFIRMATIONS));

            group = end;
        }

        if (start < groups.Count)
            packages.Add((start, groups.Count - start));

        return packages;
    }

    #endregion
}
