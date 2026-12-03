namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// How a run's items are cut into packages: one pure function of how many items each challenge key has,
/// in the order the set first names the keys. The cut depends on the items alone, never on the pool, and
/// is made once: the preflight counts the packages with it and the run sends them.
/// <list type="bullet">
/// <item><b>Whole keys.</b> The items of one challenge key are in one package, but for a key of more items
/// than a package takes (<see cref="MAX_ITEMS"/>): that one is cut there, and what is left of it goes on
/// as a key of its own.</item>
/// <item><b>Filled in order.</b> Keys go into the package being filled until it holds
/// <see cref="Fill"/> items. One that does not fit closes the package, when that has its least
/// (<see cref="LEAST_ITEMS"/>); when it has not, the key is so large that it is a package by itself.</item>
/// <item><b>A least.</b> Every package but the last is closed with <see cref="LEAST_ITEMS"/> items or more.
/// What is left at the end is a package too, unless it is too few for a pool everywhere
/// (<see cref="UNPOOLED_ITEMS"/>): so few join the last package that has room for them.</item>
/// </list>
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
    public const int MAX_ITEMS = ProofPlanChecks.MAX_PACKAGE;

    /// <summary>The fewest items a package is closed with, while there are that many.</summary>
    public const int LEAST_ITEMS = 64;

    /// <summary>The most items of a package the largest machine checks without a pool: two for each of sixteen processes.</summary>
    public const int UNPOOLED_ITEMS = 32;

    /// <summary>The number of packages from which they grow rather than multiply, until they are full.</summary>
    public const int TARGET_PACKAGES = 128;

    #endregion

    #region Fields

    private readonly List<int> m_sizes = [];
    private readonly List<ProofPlanPiece> m_pieces;

    #endregion

    #region Constructors

    private ProofPlanPackages(int groups)
    {
        m_pieces = new List<ProofPlanPiece>(groups);
    }

    #endregion

    #region Functions

    /// <summary>How many items a package is filled with, its last key whole.</summary>
    /// <param name="items">The items of the run.</param>
    /// <returns>From <see cref="LEAST_ITEMS"/> to <see cref="MAX_ITEMS"/>.</returns>
    public static int Fill(long items)
    {
        return (int)Math.Clamp((Math.Max(0, items) + TARGET_PACKAGES - 1) / TARGET_PACKAGES, LEAST_ITEMS, MAX_ITEMS);
    }

    /// <summary>
    /// Cuts the items of a run into packages.
    /// </summary>
    /// <param name="groups">How many items each challenge key has, in the order the set first names the keys.</param>
    /// <returns>The packages.</returns>
    /// <exception cref="ArgumentNullException">There are no groups.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A key has no item.</exception>
    public static ProofPlanPackages Of(IReadOnlyList<int> groups)
    {
        ArgumentNullException.ThrowIfNull(groups);

        var fill = Fill(groups.Sum(items => (long)items));
        var plan = new ProofPlanPackages(groups.Count);
        var open = -1;
        for (var group = 0; group < groups.Count; group++)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(groups[group], 1, nameof(groups));

            var left = groups[group];
            for (; left > MAX_ITEMS; left -= MAX_ITEMS)
                plan.Add(group, plan.Open(), MAX_ITEMS);

            if (open >= 0 && plan.m_sizes[open] + left > MAX_ITEMS)
            {
                // A key that finds no room beside less than the least is nearly a whole package itself.
                if (plan.m_sizes[open] < LEAST_ITEMS)
                {
                    plan.Add(group, plan.Open(), left);
                    continue;
                }

                open = -1;
            }

            if (open < 0)
                open = plan.Open();

            plan.Add(group, open, left);
            if (plan.m_sizes[open] >= fill)
                open = -1;
        }

        if (open >= 0 && plan.m_sizes[open] <= UNPOOLED_ITEMS)
            plan.Join(open);

        return plan;
    }

    #endregion

    #region Tools

    private int Open()
    {
        m_sizes.Add(0);
        return m_sizes.Count - 1;
    }

    private void Add(int group, int package, int items)
    {
        m_pieces.Add(new ProofPlanPiece(group, package, items));
        m_sizes[package] += items;
    }

    /// <summary>Puts the items of a small package into the last other one that has room for them all; leaves it when none has.</summary>
    private void Join(int small)
    {
        var into = m_sizes.Count - 1;
        while (into >= 0 && (into == small || m_sizes[into] + m_sizes[small] > MAX_ITEMS))
            into--;

        if (into < 0)
            return;

        m_sizes[into] += m_sizes[small];
        m_sizes.RemoveAt(small);

        // The packages behind the one that is gone move up by one.
        for (var at = 0; at < m_pieces.Count; at++)
        {
            var package = m_pieces[at].Package == small ? into : m_pieces[at].Package;
            m_pieces[at] = m_pieces[at] with { Package = package > small ? package - 1 : package };
        }
    }

    #endregion

    #region Properties

    /// <summary>The items of each package.</summary>
    public IReadOnlyList<int> Sizes => m_sizes;

    /// <summary>The items of the largest package; 0 without one.</summary>
    public int Largest => m_sizes.Count == 0 ? 0 : m_sizes.Max();

    /// <summary>
    /// Which items are in which package: a key's pieces stand in the order of its items, and the keys in the
    /// order the set first names them. All but a key of more than <see cref="MAX_ITEMS"/> items has one.
    /// </summary>
    public IReadOnlyList<ProofPlanPiece> Pieces => m_pieces;

    #endregion
}
