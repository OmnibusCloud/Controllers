using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Data.Benchmark;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// Measures confirmations: one small pair of exports (<see cref="ProofBenchmarkPair"/>) confirmed several
/// times, as many at once as the machine holds comparators. It needs the toolchain and no library. The
/// machine is asked first, and one that cannot hold a comparator fetches nothing.
/// </summary>
internal static class ProofBenchmarkConfirm
{
    #region Constants

    /// <summary>How often each place confirms the pair: the first one also brings the toolchain's programs into the system's memory.</summary>
    public const int ROUNDS = 3;

    #endregion

    #region Functions

    /// <summary>
    /// Measures a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="folder">A folder for the measurement.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="token">Cancels it.</param>
    /// <returns>The rate, or the unmeasured result with why.</returns>
    /// <exception cref="OperationCanceledException">It was cancelled; nothing of it runs any more.</exception>
    public static async Task<WitBenchmarkResult> MeasureAsync(ProofNode node, string folder, ILogger logger, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(logger);

        var asked = node.Admission.Ask(ProofConfirmRequest.LEAST_SHARE);
        if (asked.Degree == 0)
            return ProofBenchmark.Unmeasured(asked.Reason);

        var watch = Stopwatch.StartNew();
        using (await node.TurnAsync(token).ConfigureAwait(false))
        {
            using var profile = await node.PrepareAsync(ProofProfileUse.Confirm, null, logger, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (!profile.IsReady)
                return ProofBenchmark.Unmeasured(ProofNodeFaults.Of(profile, ProofProfileUse.Confirm).Message);

            return await Task.Factory.StartNew(() => Measure(node, profile, folder, watch, logger, token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
                .ConfigureAwait(false);
        }
    }

    #endregion

    #region Tools

    private static WitBenchmarkResult Measure(ProofNode node, ProofProfileAnswer profile, string folder, Stopwatch watch, ILogger logger, CancellationToken token)
    {
        var pair = node.Lean.Pair(profile.Setup!, Path.Combine(folder, "pair"), token);
        if (pair.Problem.Length > 0)
        {
            logger.LogWarning("Proof: the benchmark's pair of exports was not made: {Problem}", pair.Problem);
            return ProofBenchmark.Unmeasured(ProofBenchmark.FAILED);
        }

        // Asked again: the preparation may have taken minutes.
        var degree = Math.Max(1, node.Admission.Ask(ProofConfirmRequest.LEAST_SHARE).Degree);
        var results = new ProofConfirmResult[degree * ROUNDS];
        ProofNodePlaces.Run(results.Length, degree, (index, ending) =>
        {
            var own = Path.Combine(folder, "confirm-" + index);
            Directory.CreateDirectory(own);
            results[index] = node.Lean.Confirm(profile.Setup!, pair.Request(own), ending);
            ProofNodeFolders.Remove(own);
        }, token);

        var wrong = results.FirstOrDefault(result => result.Result != ProofRunWords.CONFIRMED);
        if (wrong == null)
            return ProofBenchmark.Rate(results.Length, results.Sum(result => result.Seconds), degree, watch.Elapsed);

        logger.LogWarning("Proof: the benchmark's pair was not confirmed: {Outcome}, {Execution} {Refusal}: {Message}", wrong.Outcome, wrong.Execution, wrong.Refusal, wrong.Message);
        return ProofBenchmark.Unmeasured(wrong.Execution == ProofResultWords.COMPLETED ? ProofBenchmark.WRONG : ProofBenchmark.FAILED);
    }

    #endregion
}
