using OutWit.Math.Simulation.Model.Problem;

namespace OutWit.Controller.Simulation.Parareal.Utils;

using Math = System.Math; // must be inside the namespace: OutWit.Math.* shadows System.Math

/// <summary>
/// What the coarse propagator costs the server, and what a job may ask of it. The server factorizes the
/// coarse problem once for a job, on one core, before the first wave. Meant to be cheap beside the fine
/// one, it becomes as large as that when the cells of the axes have no common factor of 2, 3 or 4: then
/// it runs on the fine grid itself, and the job waits for the machine all jobs share.
/// </summary>
public static class PararealCoarseProblem
{
    #region Constants

    /// <summary>
    /// The largest coarse factor the server makes for one job: 12 GB, a cube of about 90 nodes a side.
    /// It is this high on purpose and not for good. The programs that send these jobs choose the grid
    /// from the size of the body, up to a million nodes and without a look at common factors, and
    /// their users cannot choose another: a lower limit would turn their decks away. Before the kernel was
    /// shared by all steps of a job the server made and kept two of each, so 12 GB once is no more than
    /// it held then. When the grids come with a common factor this can go down to the 4 GB from which on
    /// the job warns.
    /// </summary>
    public const long MAX_FACTOR_BYTES = 12_000_000_000;

    /// <summary>From this size on the job says how long it will wait: a cube of about 72 nodes a side.</summary>
    public const long WARNING_FACTOR_BYTES = 4_000_000_000;

    /// <summary>A factor of this size, a cube of 40 nodes a side, ...</summary>
    private const double MEASURED_BYTES = 0.2e9;

    /// <summary>... takes this long on one core of a desktop machine.</summary>
    private const double MEASURED_MINUTES = 0.21;

    /// <summary>How the time grows with the size, between the measured cubes of 16 and 64 nodes.</summary>
    private const double GROWTH = 1.25;

    private const double GIGABYTE = 1e9;

    #endregion

    #region Functions

    /// <summary>
    /// Refuses a coarse problem that is too large for the machine all jobs share.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="coarsening">The coarsening its kernel has.</param>
    /// <param name="factorBytes">What the coarse factor would take.</param>
    /// <exception cref="InvalidOperationException">It would take more than one job may.</exception>
    public static void RequireAllowed(SimulationModelDefinition model, int coarsening, long factorBytes)
    {
        if (factorBytes > MAX_FACTOR_BYTES)
            throw new InvalidOperationException(FormattableString.Invariant(
                $"{Describe(model, coarsening, factorBytes)}, more than the {MAX_FACTOR_BYTES / GIGABYTE:F0} GB one job may take there. {Advise(coarsening)}"));
    }

    /// <summary>
    /// What to tell the one who waits, before the waiting begins.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="coarsening">The coarsening its kernel has.</param>
    /// <param name="factorBytes">What the coarse factor will take.</param>
    /// <returns>The size and the time in words, or null when it is not worth a word.</returns>
    public static string? DescribeWait(SimulationModelDefinition model, int coarsening, long factorBytes)
    {
        if (factorBytes < WARNING_FACTOR_BYTES)
            return null;

        return $"{Describe(model, coarsening, factorBytes)} and will keep it busy for about {InWords(EstimateMinutes(factorBytes))} before the first time slab is sent out. {Advise(coarsening)}";
    }

    private static string Describe(SimulationModelDefinition model, int coarsening, long factorBytes)
    {
        return FormattableString.Invariant(
            $"The coarse propagator of this grid ({model.Nx} x {model.Ny} x {model.Nz} nodes, coarsening {coarsening}) needs {factorBytes / GIGABYTE:F1} GB on the server");
    }

    private static string Advise(int coarsening)
    {
        return coarsening == 1
            ? "The cells per axis (nodes - 1) have no common factor of 2, 3 or 4, so it runs on the fine grid: 81, 97 or 109 nodes an axis are cheap where 80, 96 or 108 are not."
            : "A larger Coarsening, or a coarser grid, makes it cheaper.";
    }

    private static double EstimateMinutes(long factorBytes)
    {
        return MEASURED_MINUTES * Math.Pow(factorBytes / MEASURED_BYTES, GROWTH);
    }

    private static string InWords(double minutes)
    {
        return minutes switch
        {
            < 15 => "ten minutes",
            < 25 => "twenty minutes",
            < 45 => "half an hour",
            < 90 => "an hour",
            _ => "more than an hour"
        };
    }

    #endregion
}
