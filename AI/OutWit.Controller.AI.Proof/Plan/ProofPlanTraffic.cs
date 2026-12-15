using System.Globalization;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Settlement;

namespace OutWit.Controller.AI.Proof.Plan;

/// <summary>
/// What a run moves between its machines and the server, in round numbers. Nearly all of it is exports: an
/// accepted item's goes from the machine that checked it to the server, and from there to the machines that
/// confirm it, with the export of its challenge, which two machines make, and three more where those two differ; and an
/// accepted item the sample checks again sends two more. How many items will be accepted is not known before the run, so
/// the figures are for a run in which every taken item is.
/// <para>
/// The sizes are typical ones and no bound. They are the medians over the 646 items the controller is measured
/// with (333 accepted items' exports, 497 challenges'), made smaller by the factor a node's packing gives
/// (<see cref="PACKED"/>): as it travels and is kept, an export is one zstd frame.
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

    /// <summary>
    /// How many times smaller an export is as it travels and is kept. Measured by the node's own job on forty of
    /// the 646 items, with zstd at the level a node packs with (5): the 19 accepted items' exports 6.38 times,
    /// the 39 challenges' 6.40, 1,455 MB to 228 MB in all, and about the same at the median and at the largest; the
    /// same bytes on Linux and on Windows. The job states its figures on every run and fails when they leave
    /// this one.
    /// </summary>
    public const double PACKED = 6.4;

    /// <summary>An accepted item's export as it travels, in kilobytes: the median (43.6 MB) by the factor.</summary>
    public const int ITEM_PACKED_KILOBYTES = 6_800;

    /// <summary>A challenge's export as it travels, in kilobytes: the median (20.3 MB) by the factor.</summary>
    public const int CHALLENGE_PACKED_KILOBYTES = 3_200;

    /// <summary>
    /// The exports of a challenge that are reckoned: those of the two machines that are asked. What goes out once more
    /// adds to the figures, as the sentence about them says.
    /// </summary>
    public const int CHALLENGE_COPIES = 2;

    /// <summary>The machines that confirm an accepted item.</summary>
    public const int CONFIRMATION_COPIES = 2;

    /// <summary>The machines that check an item again.</summary>
    public const int RECHECK_COPIES = 2;

    /// <summary>The sentence about the sizes the figures are made of.</summary>
    public static readonly string FIGURES = string.Create(CultureInfo.InvariantCulture,
        $"The sizes are typical figures and not a bound: an accepted item's export is {ITEM_EXPORT_MEGABYTES} MB at the median (the largest measured {LARGEST_ITEM_EXPORT_MEGABYTES} MB) and travels as {ITEM_PACKED_KILOBYTES / 1_000.0:F1} MB, "
        + $"a challenge's is {CHALLENGE_EXPORT_MEGABYTES} MB and travels as {CHALLENGE_PACKED_KILOBYTES / 1_000.0:F1} MB; work that is sent again adds to them.");

    private const int KILOBYTES_PER_MEGABYTE = 1_000;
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
        var confirmed = options.Confirm == ProofConfirm.Sample ? ProofSample.Count(options.ConfirmRate, items, 0) : items;
        var exported = Math.Min(confirmed, challenges);
        var rechecked = (long)RECHECK_COPIES * ProofSample.Count(options.RecheckRate, items, ProofSample.LEAST_RECHECKS);
        return new ProofPlanTraffic
        {
            SentMegabytes = (((long)items + rechecked) * ITEM_PACKED_KILOBYTES + (long)exported * CHALLENGE_COPIES * CHALLENGE_PACKED_KILOBYTES) / KILOBYTES_PER_MEGABYTE,
            FetchedMegabytes = CONFIRMATION_COPIES * ((long)confirmed * ITEM_PACKED_KILOBYTES + (long)exported * CHALLENGE_PACKED_KILOBYTES) / KILOBYTES_PER_MEGABYTE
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
