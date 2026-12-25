using System.Collections;
using System.Linq;
using Microsoft.Extensions.Logging;
using OutWit.Math.Simulation;
using OutWit.Controller.Simulation.Schwarz.Activities;
using OutWit.Controller.Simulation.Schwarz.Utils;
using OutWit.Engine.Data.ActivityAdapters;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Utils;
using OutWit.Engine.Interfaces;
using OutWit.Math.Simulation.Model.Results;
using OutWit.Math.Simulation.Model.Schwarz;

namespace OutWit.Controller.Simulation.Schwarz.Adapters;

internal sealed class WitActivityAdapterSchwarzAssemble : WitActivityAdapterFunction<WitActivitySchwarzAssemble>
{
    #region Constructors

    public WitActivityAdapterSchwarzAssemble(IWitProcessingManager processingManager, IWitBlobService blobService, ILogger logger)
        : base(processingManager, logger)
    {
        BlobService = blobService;
    }

    #endregion

    #region Processing

    protected override async Task Process(WitActivitySchwarzAssemble activity, IWitVariablesCollection pool, IWitActivityStatus? activityStatus, WitProcessingStatus status)
    {
        if (!pool.TryGetValue(activity.Plan, out SchwarzPlanData? plan) || plan == null)
            throw new InvalidOperationException("Failed to get parameter 'Plan'.");

        if (!pool.TryGetObject(activity.Wave, out var waveObject) || waveObject is not IEnumerable waveEnumerable)
            throw new InvalidOperationException("Failed to get parameter 'Wave'.");

        if (!pool.TryGetValue(activity.State, out SchwarzRoundData? state) || state == null)
            throw new InvalidOperationException("Failed to get parameter 'State'.");

        var wave = waveEnumerable.OfType<SchwarzResultData>().OrderBy(result => result.SubdomainIndex).ToList();
        if (wave.Count != plan.Parts)
            throw new InvalidOperationException($"Schwarz.Assemble expected {plan.Parts} wave results, got {wave.Count}.");

        for (var i = 0; i < wave.Count; i++)
        {
            // Count alone would let a duplicate+missing pair leave a region zeroed.
            if (wave[i].SubdomainIndex != i)
                throw new InvalidOperationException($"Schwarz.Assemble: wave is not a permutation of subdomains (expected index {i}, got {wave[i].SubdomainIndex}).");
        }

        double[]? globalField = null;
        int[]? globalDims = null;
        var cancellation = ProcessingManager.CancellationToken(status.JobId);

        foreach (var result in wave)
        {
            cancellation.ThrowIfCancellationRequested();

            if (result.FieldBlobId == null)
                throw new InvalidOperationException($"Schwarz.Assemble: subdomain {result.SubdomainIndex} carries no field slice — Assemble consumes the final emit wave only.");

            var slicePath = await BlobService.GetLocalPathAsync(result.FieldBlobId.Value);
            var slice = SimulationFieldSlice.FromBlobBytes(await File.ReadAllBytesAsync(slicePath));

            var broken = Array.FindIndex(slice.Values, value => !double.IsFinite(value));
            if (broken >= 0)
                throw new InvalidOperationException($"Schwarz.Assemble: the field of subdomain {result.SubdomainIndex} is not finite (value {broken} of {slice.Values.Length} is {slice.Values[broken]}).");

            globalDims ??= slice.GlobalDims;
            globalField ??= new double[globalDims[0] * globalDims[1] * globalDims[2]];

            slice.PasteInto(globalField);
        }

        var assembled = new SimulationFieldSlice
        {
            PartIndex = SimulationFieldSlice.FULL_FIELD_PART_INDEX,
            GlobalDims = globalDims!,
            Lo = [0, 0, 0],
            Hi = (int[])globalDims!.Clone(),
            Values = globalField!,
            Convergence = new SimulationConvergenceInfo
            {
                Converged = state.IsConverged(),
                Iterations = state.Round,
                Eps = state.Eps,
                Scale = state.InitialResidual
            }
        };
        assembled.Convergence.History.AddRange(state.History);

        var fieldBlobId = await BlobService.UploadBytesAsync(assembled.ToBlobBytes(), "field.owsm");

        if (!pool.TrySetValue(activity.ReturnReference, fieldBlobId))
            throw new InvalidOperationException($"Failed to set return value '{activity.ReturnReference}'.");

        if (!state.IsConverged())
        {
            // The job completes: the field may still be of use. Whoever started it has to be told all the same.
            Logger.LogWarning("Schwarz.Assemble: {Warning}", SchwarzProgress.DescribeUnconverged(state));
            ProcessingManager.Trace(status.JobId, $"Warning: {SchwarzProgress.DescribeUnconverged(state)}");
        }

        JobProgressReporter.Report(ProcessingManager, status.JobId, 1.0, SchwarzProgress.DescribeAssembled(state));
    }

    #endregion

    #region Parsing

    protected override WitActivitySchwarzAssemble CreateActivity(IWitParameter[] parameters)
    {
        try
        {
            if (parameters.Length != 3)
                throw new ArgumentException($"Expected 3 parameter(s), got {parameters.Length}.");

            if (parameters[0] is not IWitReference plan)
                throw new ArgumentException("Parameter 'Plan' must be a variable reference.");

            if (parameters[1] is not IWitReference wave)
                throw new ArgumentException("Parameter 'Wave' must be a variable reference.");

            if (parameters[2] is not IWitReference state)
                throw new ArgumentException("Parameter 'State' must be a variable reference.");

            return new WitActivitySchwarzAssemble
            {
                Plan = plan,
                Wave = wave,
                State = state
            };
        }
        catch (Exception e)
        {
            Logger.LogError(e, "Failed to parse activity parameters.");
            throw;
        }
    }

    #endregion

    #region Properties

    private IWitBlobService BlobService { get; }

    #endregion
}
