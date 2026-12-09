namespace OutWit.Controller.AI.Proof.Certify;

/// <summary>
/// The fast stage's batches of modules, across the width of the group: as many batches as machines can take a batch
/// (the number the host's planner reads for an activity, never which machines), so that with two copies a package every
/// such machine gets about one batch a copy. Every module is in exactly one batch; a batch is a run of the manifest's
/// modules in its order (modules of one folder share imports, which a machine then reads once into its page cache), and
/// the sizes differ by one at the most. When the host cannot say how many machines there are, a batch holds
/// <see cref="MODULES_PER_BATCH_UNKNOWN"/> modules. There are never more batches than modules nor than
/// <see cref="MAX_BATCHES"/>.
/// </summary>
internal static class ProofReplayBatches
{
    #region Constants

    /// <summary>The modules of a batch when the host cannot say how many machines take one.</summary>
    public const int MODULES_PER_BATCH_UNKNOWN = 64;

    /// <summary>The most batches of a run.</summary>
    public const int MAX_BATCHES = 1_024;

    #endregion

    #region Functions

    /// <summary>
    /// The batches of a manifest's modules.
    /// </summary>
    /// <param name="modules">How many modules the manifest lists.</param>
    /// <param name="machines">How many machines can take a batch; null when the host cannot say.</param>
    /// <returns>The batches, each the places of its modules in the manifest's list, in order.</returns>
    /// <exception cref="ArgumentOutOfRangeException">There is no module.</exception>
    public static List<List<int>> Of(int modules, int? machines)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(modules, 1);

        var count = Count(modules, machines);
        var batches = new List<List<int>>(count);
        var start = 0;
        for (var batch = 0; batch < count; batch++)
        {
            // The first (modules mod count) batches take one module more.
            var size = modules / count + (batch < modules % count ? 1 : 0);
            batches.Add([.. Enumerable.Range(start, size)]);
            start += size;
        }

        return batches;
    }

    /// <summary>How many batches a manifest's modules make.</summary>
    /// <param name="modules">How many modules the manifest lists.</param>
    /// <param name="machines">How many machines can take a batch; null when the host cannot say.</param>
    /// <returns>The number, from 1 to the modules and to <see cref="MAX_BATCHES"/>.</returns>
    public static int Count(int modules, int? machines)
    {
        var wanted = machines is { } width ? width : (modules + MODULES_PER_BATCH_UNKNOWN - 1) / MODULES_PER_BATCH_UNKNOWN;
        return Math.Clamp(wanted, 1, Math.Min(modules, MAX_BATCHES));
    }

    #endregion
}
