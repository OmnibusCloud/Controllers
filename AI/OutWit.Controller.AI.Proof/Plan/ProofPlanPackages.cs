using OutWit.Controller.AI.Proof.Delivery;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// How a run's items are cut into packages: one pure function of how many items the set's reader took. The
/// items are dealt, item <c>i</c> of the taken ones into package <c>i mod P</c>, so the packages differ by one
/// item at the most, and none holds the hard end of a set or all the attempts at one theorem when they stand
/// together in it. How many packages there are depends on the number of items alone, never on the pool, and is
/// said once: the preflight counts the packages with it and the run sends them.
/// <para>
/// With <c>F</c> = <c>n / 128</c> rounded up, but 64 at the least and 256 at the most, <c>n</c> items make
/// <c>n / F</c> packages rounded down, and never fewer than it takes to have 256 items at the most in each.
/// </para>
/// <para>
/// Why the items of one challenge are not kept together: a machine shares nothing between them, so a
/// challenge spread over machines costs nothing, while one kept whole would have all the attempts at one hard
/// theorem wait for one machine as the others have nothing to do.
/// </para>
/// <para>
/// The least comes from what a package costs a machine before its first item. The pooled processes a
/// machine checks with live as long as a package: every package starts its own, and each imports the
/// profile again (3 to 9 seconds when the machine has its files in memory). A package of two items for
/// each process, or fewer, is not worth a pool at all, and a machine runs at most sixteen processes: so a
/// package needs more than 32 items to be pooled everywhere. With 64 each process of the largest machine
/// has four of them, and of a machine of four processes sixteen, whose checking takes ten times as long
/// as the import. Beyond the least a package grows only when there would be more than
/// <see cref="TARGET_PACKAGES"/>: machines get their shares in whole packages, so many small ones divide
/// the work better than few large ones, and 128 are enough for the pool of one trust domain.
/// </para>
/// </summary>
internal sealed class ProofPlanPackages
{
    #region Constants

    /// <summary>The most items of a package: what a node takes.</summary>
    public const int MAX_ITEMS = ProofPackageCodec.MAX_ENTRIES;

    /// <summary>The fewest items of a package, while there are that many.</summary>
    public const int LEAST_ITEMS = 64;

    /// <summary>The number of packages from which they grow rather than multiply, until they are full.</summary>
    public const int TARGET_PACKAGES = 128;

    #endregion

    #region Constructors

    private ProofPlanPackages(int items, int count)
    {
        Items = items;
        Count = count;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Says the packages of a run.
    /// </summary>
    /// <param name="items">How many items were taken.</param>
    /// <returns>The packages; none without an item.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The number is below 0.</exception>
    public static ProofPlanPackages Of(int items)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(items);
        if (items == 0)
            return new ProofPlanPackages(0, 0);

        var fill = Math.Clamp(RoundedUp(items, TARGET_PACKAGES), LEAST_ITEMS, MAX_ITEMS);
        return new ProofPlanPackages(items, Math.Max(Math.Max(1, items / fill), RoundedUp(items, MAX_ITEMS)));
    }

    /// <summary>The items of a package.</summary>
    /// <param name="package">The package, from 0.</param>
    /// <returns>Their places among the taken items, in order.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no such package.</exception>
    public IReadOnlyList<int> ItemsOf(int package)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(package);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(package, Count);

        var items = new int[(Items - package + Count - 1) / Count];
        for (var at = 0; at < items.Length; at++)
            items[at] = package + at * Count;

        return items;
    }

    #endregion

    #region Tools

    private static int RoundedUp(int items, int each)
    {
        return (int)(((long)items + each - 1) / each);
    }

    #endregion

    #region Properties

    /// <summary>The items of the run.</summary>
    public int Items { get; }

    /// <summary>The packages.</summary>
    public int Count { get; }

    /// <summary>The items of the largest package; 0 without one.</summary>
    public int Largest => Count == 0 ? 0 : RoundedUp(Items, Count);

    #endregion
}
