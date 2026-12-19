using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Node;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// How the entries of a fan-out are cut into packages: one pure function of how many entries there are and of how many
/// machines each package goes to. The entries are dealt, entry <c>i</c> into package <c>i mod P</c>, so the packages
/// differ by one entry at the most, and none holds the hard end of a set or all the attempts at one theorem when they
/// stand together in it. How many packages there are depends on those two numbers alone, never on the pool, and is
/// said once: the preflight counts the packages of the items with it and the run sends them.
/// <para>
/// <b>Once a package</b>, as the items go: with <c>F</c> = <c>n / 128</c> rounded up, but 64 at the least and 256 at
/// the most, <c>n</c> items make <c>n / F</c> packages rounded down, and never fewer than it takes to have 256 items at
/// the most in each. A package goes to one machine, and Grid deals the packages by the machines' rates: a machine
/// that would end later than the others is given none.
/// </para>
/// <para>
/// <b>Copied</b>, as every other fan-out of a run goes (two or three copies a package, each on another machine): with
/// <c>F</c> = <c>n</c> times the copies <c>/ 128</c> rounded up, but <see cref="LEAST_COPIED"/> at the least and 256 at
/// the most, the same. Here the cut decides how long the fan-out takes: it waits for every copy, a machine holds one copy
/// of a package at the most, and a copy is the whole package. With one package of all the entries its copies go to as
/// many machines, and the slowest of them works through all of them while the others have nothing to do. Cut small,
/// the copies the fastest machine cannot take spread over the others by their rates, and a copy on the slowest machine
/// able to take one ends near the others.
/// </para>
/// <para>
/// Why the items of one challenge are not kept together: a machine shares nothing between them, so a
/// challenge spread over machines costs nothing, while one kept whole would have all the attempts at one hard
/// theorem wait for one machine as the others have nothing to do.
/// </para>
/// <para>
/// The least of the items comes from what a package costs a machine before its first item. The pooled processes a
/// machine checks with live as long as a package: every package starts its own, and each imports the
/// profile again (3 to 9 seconds when the machine has its files in memory). A package of two items for
/// each process, or fewer, is not worth a pool at all, and a machine runs at most sixteen processes: so a
/// package needs more than 32 items to be pooled everywhere. With 64 each process of the largest machine
/// has four of them, and of a machine of four processes sixteen, whose checking takes ten times as long
/// as the import. Beyond the least a package grows only when there would be more than
/// <see cref="TARGET_PACKAGES"/>: machines get their shares in whole packages, so many small ones divide
/// the work better than few large ones, and 128 are enough for the pool of one trust domain.
/// </para>
/// <para>
/// The least of a copied package is lower, because where its copies wait for the slowest machine, the time of that
/// machine is what a large package costs, and that machine runs one process. A package costs it about ten seconds
/// before its first entry (its pooled process imports the profile, up to nine seconds; fetching and sending back, about
/// one), and an item about seventeen there: with eight entries the package's own cost is under a tenth of its time.
/// Eight is also what keeps the largest machine busy: it works on two packages at once (<see cref="ProofNode.TURNS"/>)
/// with at most sixteen processes (<see cref="ProofDegree.CEILING"/>). Beyond the least a copied package grows only
/// when there would be more than <see cref="TARGET_PACKAGES"/> copies: what Grid deals is copies.
/// </para>
/// </summary>
internal sealed class ProofPlanPackages
{
    #region Constants

    /// <summary>The most items of a package: what a node takes.</summary>
    public const int MAX_ITEMS = ProofPackageCodec.MAX_ENTRIES;

    /// <summary>The fewest items of a package that goes to one machine, while there are that many.</summary>
    public const int LEAST_ITEMS = 64;

    /// <summary>The fewest entries of a package whose copies go to several machines, while there are that many: two packages at work on the largest machine keep it busy.</summary>
    public const int LEAST_COPIED = ProofDegree.CEILING / ProofNode.TURNS;

    /// <summary>The number of what Grid deals (packages, or their copies) from which packages grow rather than multiply, until they are full.</summary>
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
    /// Says the packages of a run's items, each of which goes to one machine.
    /// </summary>
    /// <param name="items">How many items were taken.</param>
    /// <returns>The packages; none without an item.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The number is below 0.</exception>
    public static ProofPlanPackages Of(int items)
    {
        return Of(items, 1);
    }

    /// <summary>
    /// Says the packages of a fan-out.
    /// </summary>
    /// <param name="entries">How many entries it sends.</param>
    /// <param name="copies">How many machines each package goes to: 1 for the items, the fan-out's copies for the others.</param>
    /// <returns>The packages; none without an entry.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The number of entries is below 0, or the copies below 1.</exception>
    public static ProofPlanPackages Of(int entries, int copies)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(entries);
        ArgumentOutOfRangeException.ThrowIfLessThan(copies, 1);
        if (entries == 0)
            return new ProofPlanPackages(0, 0);

        var least = copies == 1 ? LEAST_ITEMS : LEAST_COPIED;
        var fill = Math.Clamp(RoundedUp((long)entries * copies, TARGET_PACKAGES), least, MAX_ITEMS);
        return new ProofPlanPackages(entries, (int)Math.Max(Math.Max(1, entries / fill), RoundedUp(entries, MAX_ITEMS)));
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

    private static long RoundedUp(long items, int each)
    {
        return (items + each - 1) / each;
    }

    #endregion

    #region Properties

    /// <summary>The items of the run.</summary>
    public int Items { get; }

    /// <summary>The packages.</summary>
    public int Count { get; }

    /// <summary>The items of the largest package; 0 without one.</summary>
    public int Largest => Count == 0 ? 0 : (int)RoundedUp(Items, Count);

    #endregion
}
