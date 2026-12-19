using OutWit.Math.Simulation;
using OutWit.Math.Simulation.Numerics;
using OutWit.Math.Simulation.Parareal;
using OutWit.Engine.Interfaces;
using OutWit.Math.Simulation.Model.Parareal;
using OutWit.Math.Simulation.Model.Problem;

namespace OutWit.Controller.Simulation.Parareal.Utils;

/// <summary>
/// Per-process kernel cache for server-side adapters (Slice/Init/Correct run
/// every round): factorizations are built once per (model, plan-parameters)
/// key and reused. The key holds the coarsening that was FOUND, never the 0 that
/// asks for it: with the 0 in it Slice and Init named two kernels, and the server
/// factorized the coarse problem twice. Bounded by memory and by time via
/// SimulationComputeCache, and poison-evicting.
/// </summary>
internal static class PararealKernelCache
{
    #region Constants

    private const int MAX_CACHED_KERNELS = 16;

    /// <summary>
    /// The largest coarse factor the server makes for one job: 4 GB, a cube of about 72 nodes a side,
    /// some ten minutes on one core. The coarse propagator is meant to be cheap beside the fine one;
    /// where it would be larger it runs on the fine grid itself, and the job would spend its time on
    /// the machine all jobs share and not on the nodes.
    /// </summary>
    public const long MAX_COARSE_FACTOR_BYTES = 4_000_000_000;

    private const double GIGABYTE = 1e9;

    /// <summary>How long a kernel nobody asks for stays in memory: a job that is over never asks again.</summary>
    private static readonly TimeSpan CACHE_IDLE_TIME = TimeSpan.FromMinutes(30);

    #endregion

    #region Fields

    private static readonly SimulationComputeCache<string, PararealKernel> m_kernels = new(MAX_CACHED_KERNELS, FactorizationMemory.Budget, CACHE_IDLE_TIME);

    #endregion

    #region Functions

    /// <summary>The coarsening the kernel of these options will have.</summary>
    /// <param name="blobService">Where the model is.</param>
    /// <param name="modelBlobId">The model.</param>
    /// <param name="requested">What the options ask for, 0 = auto.</param>
    /// <returns>The factor, at least 1.</returns>
    public static async Task<int> ResolveCoarseningAsync(IWitBlobService blobService, Guid modelBlobId, int requested)
    {
        var modelPath = await blobService.GetLocalPathAsync(modelBlobId);

        return PararealKernel.ResolveCoarsening(SimulationModelDefinition.FromBlobBytes(await File.ReadAllBytesAsync(modelPath)), requested);
    }

    /// <summary>The kernel of these parameters, built when it is not there.</summary>
    /// <param name="blobService">Where the model is.</param>
    /// <param name="modelBlobId">The model.</param>
    /// <param name="slabs">Time slabs.</param>
    /// <param name="coarsening">The coarsening as <see cref="ResolveCoarseningAsync"/> found it.</param>
    /// <param name="totalTime">Simulated end time.</param>
    /// <param name="fineStepsPerSlab">Fine steps across a slab.</param>
    /// <param name="cancellation">The job's token.</param>
    /// <returns>The kernel.</returns>
    /// <exception cref="InvalidOperationException">The model is not valid, or its coarse problem is too large for the server.</exception>
    public static async Task<PararealKernel> GetOrCreateAsync(
        IWitBlobService blobService,
        Guid modelBlobId,
        int slabs,
        int coarsening,
        double totalTime,
        int fineStepsPerSlab,
        CancellationToken cancellation)
    {
        if (coarsening < 1)
            throw new ArgumentException($"A kernel is named by the coarsening that was found, got {coarsening}.");

        var key = $"{modelBlobId:N}:{slabs}:{coarsening}:{totalTime:R}:{fineStepsPerSlab}";
        var modelPath = await blobService.GetLocalPathAsync(modelBlobId);

        return m_kernels.GetOrCreate(key, reserve =>
        {
            var model = SimulationModelDefinition.FromBlobBytes(File.ReadAllBytes(modelPath));
            var context = new FactorizationContext(cancellation, bytes =>
            {
                RequireCoarseFits(model, coarsening, bytes);
                reserve(bytes);
            });

            return new PararealKernel(model, slabs, coarsening, totalTime, fineStepsPerSlab, context);
        });
    }

    /// <summary>The kernel of a plan.</summary>
    /// <param name="blobService">Where the model is.</param>
    /// <param name="plan">The plan <c>Parareal.Slice</c> made.</param>
    /// <param name="cancellation">The job's token.</param>
    /// <returns>The kernel.</returns>
    public static Task<PararealKernel> GetOrCreateAsync(IWitBlobService blobService, PararealPlanData plan, CancellationToken cancellation)
    {
        return GetOrCreateAsync(
            blobService,
            plan.ModelBlobId,
            plan.Slabs,
            plan.Coarsening,
            plan.SlabBoundaries[^1],
            plan.FineStepsPerSlab,
            cancellation);
    }

    /// <summary>
    /// Refuses a coarse problem that is too large for the machine all jobs share.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="coarsening">The coarsening of its kernel.</param>
    /// <param name="bytes">What the coarse factor would take.</param>
    /// <exception cref="InvalidOperationException">It would take more than one job may.</exception>
    internal static void RequireCoarseFits(SimulationModelDefinition model, int coarsening, long bytes)
    {
        if (bytes <= MAX_COARSE_FACTOR_BYTES)
            return;

        var advice = coarsening == 1
            ? "The cells per axis (nodes - 1) have no common factor of 2, 3 or 4, so it runs on the fine grid. Choose a grid that has one (81, 97, 109 nodes rather than 80, 96, 108), or set Coarsening to a factor that divides the cells of every axis."
            : "Coarsen the grid, or set a larger Coarsening.";

        throw new InvalidOperationException(FormattableString.Invariant(
            $"The coarse propagator of this grid ({model.Nx} x {model.Ny} x {model.Nz} nodes, coarsening {coarsening}) needs {bytes / GIGABYTE:F1} GB on the server, more than the {MAX_COARSE_FACTOR_BYTES / GIGABYTE:F0} GB one job may take there. {advice}"));
    }

    #endregion
}
