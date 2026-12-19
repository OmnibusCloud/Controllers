using OutWit.Controller.AI.Proof.Plan;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// The packages a machine is measured with, by how many processes it holds at once: as many entries as keep every one
/// of them at work twice over, in packages of the size a run's copied fan-outs send
/// (<see cref="ProofPlanPackages.LEAST_COPIED"/>). Twice, so that what is measured is a machine at work and not one
/// entry on each of its processes; of that size, because a package's own cost is spread over its entries, and because a
/// machine of many processes has several packages at work beside each other. A machine of one or two processes has at
/// least <see cref="HALF"/> a package, and a whole one where a package costs something before its first entry: in a
/// benchmark of two exports each took such a machine half the time one took it in the runs that were measured.
/// </summary>
internal static class ProofBenchmarkCut
{
    #region Constants

    /// <summary>How many entries each process of the machine has.</summary>
    public const int ROUNDS = 2;

    /// <summary>The entries of a whole package.</summary>
    public const int PACKAGE = ProofPlanPackages.LEAST_COPIED;

    /// <summary>The fewest entries a machine is measured with.</summary>
    public const int HALF = PACKAGE / 2;

    #endregion

    #region Functions

    /// <summary>
    /// Says the packages.
    /// </summary>
    /// <param name="degree">How many processes the machine holds at once.</param>
    /// <param name="least">The fewest entries: <see cref="HALF"/>, or <see cref="PACKAGE"/> where a package costs a machine something before its first entry.</param>
    /// <returns>How many entries each holds.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The degree or the least is below 1, or the least above a whole package.</exception>
    public static IReadOnlyList<int> Of(int degree, int least = HALF)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(degree, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(least, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(least, PACKAGE);

        var entries = Math.Max(least, ROUNDS * degree);
        return entries < PACKAGE ? [entries] : [.. Enumerable.Repeat(PACKAGE, (entries + PACKAGE - 1) / PACKAGE)];
    }

    #endregion
}
