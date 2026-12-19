using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Activities;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Writing;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Data.Processing;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Diagnostics;

/// <summary>
/// What a host can say of the machines a run would use: numbers of them and nothing else. The host answers
/// for the submitter's own scope and for one activity, what it requires of a machine applied, so the numbers
/// are those a job submitted now is planned with. No machine is asked and none is named, listed or told apart.
/// </summary>
internal static class ProofPool
{
    #region Functions

    /// <summary>
    /// The pool in totals, for the capabilities document: the machines Proof runs on, which are those that can
    /// confirm (whatever checks can confirm too); and those that hold the profile, which are those that
    /// measured themselves on it. The classes of free memory are left out: a host does not know how much of
    /// a machine is free.
    /// </summary>
    /// <param name="services">The host's services; null: none.</param>
    /// <param name="logger">Told of a host that could not answer.</param>
    /// <returns>The totals; null when the host cannot say.</returns>
    public static async Task<ProofPoolData?> SummarizeAsync(IServiceProvider? services, ILogger logger)
    {
        var confirm = await NodesAsync<WitActivityProofConfirmBatch>(services, logger).ConfigureAwait(false);
        var check = await NodesAsync<WitActivityProofCheckBatch>(services, logger).ConfigureAwait(false);
        if (confirm == null || check == null)
            return null;

        return new ProofPoolData
        {
            Nodes = confirm.Count,
            WithProfile = [ProofCountData.Of(ProofProfilePins.ID, check.Count(node => IsMeasured(node.BenchmarkResult)))]
        };
    }

    /// <summary>
    /// How many machines can take the preparation of a profile.
    /// </summary>
    /// <param name="services">The host's services; null: none.</param>
    /// <param name="logger">Told of a host that could not answer.</param>
    /// <returns>The number; null when the host cannot say.</returns>
    public static async Task<int?> PreparationsAsync(IServiceProvider? services, ILogger logger)
    {
        return (await NodesAsync<WitActivityProofPrepareProfile>(services, logger).ConfigureAwait(false))?.Count;
    }

    /// <summary>
    /// How many machines can take a batch of a replay's fast stage: the number the planner reads for the activity, the
    /// same the planner of <c>check</c> reads for its packages; never which machines.
    /// </summary>
    /// <param name="services">The host's services; null: none.</param>
    /// <param name="logger">Told of a host that could not answer.</param>
    /// <returns>The number; null when the host cannot say.</returns>
    public static async Task<int?> ReplayWidthAsync(IServiceProvider? services, ILogger logger)
    {
        return (await NodesAsync<WitActivityProofReplayModules>(services, logger).ConfigureAwait(false))?.Select(node => node.NodeId).Distinct().Count();
    }

    #endregion

    #region Tools

    /// <summary>A host that cannot answer is a host that cannot say: nothing of a run depends on these numbers.</summary>
    private static async Task<IReadOnlyList<IWitEngineActivityNode>?> NodesAsync<TActivity>(IServiceProvider? services, ILogger logger) where TActivity : IWitActivity
    {
        try
        {
            // A node has no nodes manager, and the module is loaded there too.
            var nodes = services?.GetService<IWitNodesManager>();
            return nodes == null ? null : await nodes.GetCompatibleNodes<TActivity>(WitProcessingOptions.Default).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Proof: the host could not say which machines take {Activity}", typeof(TActivity).Name);
            return null;
        }
    }

    /// <summary>A machine measures checks on the profile, which it makes ready first; one that could not be measured has no iteration.</summary>
    private static bool IsMeasured(IWitBenchmarkResult? benchmark)
    {
        return benchmark is { Iterations: > 0, Rate: > 0 } && string.Equals(benchmark.Unit, ProofBenchmark.UNIT, StringComparison.Ordinal);
    }

    #endregion
}
