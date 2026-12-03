using System.Globalization;
using OutWit.Controller.AI.Proof.Model;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// What a run moves between its machines and the server, in round numbers. Nearly all of it is exports: an
/// accepted item's goes from the machine that checked it to the server, and from there to the machines that
/// confirm it, with the export of its challenge, which three machines make. How many items will be accepted
/// is not known before the run, so the figures are for a run in which every taken item is.
/// <para>
/// The sizes are typical ones and no bound: the medians over the 646 items the controller is measured with
/// (333 accepted items' exports, 497 challenges'), and the factor their packed form is smaller by.
/// </para>
/// </summary>
internal sealed class ProofPlanTraffic
{
    #region Constants

    /// <summary>An accepted item's export at the median, in megabytes (43.6), before it is packed.</summary>
    public const int ITEM_EXPORT_MEGABYTES = 44;

    /// <summary>The largest export of an accepted item that was measured (254.8).</summary>
    public const int LARGEST_ITEM_EXPORT_MEGABYTES = 255;

    /// <summary>A challenge's export at the median, in megabytes (20.3), before it is packed.</summary>
    public const int CHALLENGE_EXPORT_MEGABYTES = 20;

    /// <summary>How many times smaller an export is as it travels and is kept.</summary>
    public const int PACKED = 6;

    /// <summary>The machines that export a challenge.</summary>
    public const int CHALLENGE_COPIES = 3;

    /// <summary>The machines that confirm an accepted item.</summary>
    public const int CONFIRMATION_COPIES = 2;

    /// <summary>The sentence about the sizes the figures are made of.</summary>
    public static readonly string FIGURES = $"The sizes are typical figures and not a bound: an accepted item's export is {ITEM_EXPORT_MEGABYTES} MB at the median (the largest measured {LARGEST_ITEM_EXPORT_MEGABYTES} MB), "
                                            + $"a challenge's {CHALLENGE_EXPORT_MEGABYTES} MB, each about {PACKED} times smaller as it travels and is kept; work that is sent again adds to them.";

    private const int MEGABYTES_PER_GIGABYTE = 1_000;
    private const int WHOLE_GIGABYTES = 10 * MEGABYTES_PER_GIGABYTE;

    #endregion

    #region Functions

    /// <summary>
    /// Reckons what a run moves when every taken item is accepted.
    /// </summary>
    /// <param name="items">The taken items.</param>
    /// <param name="challenges">Their distinct challenge keys.</param>
    /// <param name="options">The run's options, in range.</param>
    /// <returns>The figures.</returns>
    public static ProofPlanTraffic Of(int items, int challenges, ProofCheckOptionsData options)
    {
        var confirmed = options.Confirm == ProofConfirm.Sample ? ProofPlanSample.Count(options.ConfirmRate, items, 0) : items;
        var exported = Math.Min(confirmed, challenges);
        return new ProofPlanTraffic
        {
            SentMegabytes = ((long)items * ITEM_EXPORT_MEGABYTES + (long)exported * CHALLENGE_COPIES * CHALLENGE_EXPORT_MEGABYTES) / PACKED,
            FetchedMegabytes = CONFIRMATION_COPIES * ((long)confirmed * ITEM_EXPORT_MEGABYTES + (long)exported * CHALLENGE_EXPORT_MEGABYTES) / PACKED
        };
    }

    /// <summary>The figures as the preflight says them.</summary>
    /// <returns>The sentence.</returns>
    public string Describe()
    {
        return $"If every taken item were accepted, the run would move about {Size(SentMegabytes)} of exports to the server, which keeps them until the job's files expire, "
               + $"and about {Size(FetchedMegabytes)} from it to the machines that confirm. How many items are accepted is not known before the run.";
    }

    #endregion

    #region Tools

    private static string Size(long megabytes)
    {
        if (megabytes < MEGABYTES_PER_GIGABYTE)
            return $"{megabytes} MB";

        // Two digits that mean something: no tenths from ten gigabytes on.
        var gigabytes = (double)megabytes / MEGABYTES_PER_GIGABYTE;
        return gigabytes.ToString(megabytes < WHOLE_GIGABYTES ? "N1" : "N0", CultureInfo.InvariantCulture) + " GB";
    }

    #endregion

    #region Properties

    /// <summary>What the machines send to the server, and it keeps.</summary>
    public long SentMegabytes { get; private init; }

    /// <summary>What the confirming machines fetch from it.</summary>
    public long FetchedMegabytes { get; private init; }

    #endregion
}
