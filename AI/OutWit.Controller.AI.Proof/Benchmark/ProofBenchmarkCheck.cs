using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Data.Benchmark;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// Measures checks: the fixed set of items (<see cref="ProofBenchmarkItems"/>) once for each process the
/// machine holds, all of them at once, by the code a package goes through. Every verdict must be the set's
/// own. The machine is asked first, and one that cannot hold a process of the profile fetches nothing.
/// <para>
/// The client measures the activities of a controller one after another, and two of them run the profile:
/// the second is given what the first was measured at a moment ago.
/// </para>
/// </summary>
internal static class ProofBenchmarkCheck
{
    #region Constants

    /// <summary>How long a measurement serves another activity of the same work.</summary>
    public static readonly TimeSpan SHARED_FOR = TimeSpan.FromMinutes(10);

    private const int HARD_CAP_SECONDS = 120;

    #endregion

    #region Functions

    /// <summary>
    /// Measures a node, or gives what it was measured at a moment ago.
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

        if (node.Measured(SHARED_FOR) is { } measured)
            return measured;

        var asked = node.Admission.Ask();
        if (asked.Degree == 0)
            return ProofBenchmark.Unmeasured(asked.Reason);

        var watch = Stopwatch.StartNew();
        using (await node.TurnAsync(token).ConfigureAwait(false))
        {
            using var profile = await node.PrepareAsync(ProofProfileUse.Check, null, logger, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (!profile.IsReady)
                return ProofBenchmark.Unmeasured(ProofNodeFaults.Of(profile, ProofProfileUse.Check).Message);

            var result = await Task.Factory.StartNew(() => Measure(node, profile.Setup!, folder, watch, logger, token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
                .ConfigureAwait(false);
            if (result.Iterations > 0)
                node.Remember(result);

            return result;
        }
    }

    #endregion

    #region Tools

    private static WitBenchmarkResult Measure(ProofNode node, ProofLeanSetup setup, string folder, Stopwatch watch, ILogger logger, CancellationToken token)
    {
        // Asked again: the preparation may have taken minutes.
        var degree = Math.Max(1, node.Admission.Ask().Degree);
        var set = ProofBenchmarkItems.ALL;
        var items = Items(folder, degree);
        var results = Run(node, setup, folder, items, degree, token);
        token.ThrowIfCancellationRequested();

        for (var index = 0; index < results.Count; index++)
        {
            var expected = set[index % set.Count];
            var result = results[index];
            if (result.Verdict == expected.Verdict)
                continue;

            logger.LogWarning("Proof: the benchmark's item {Item} came to {Verdict}, {Execution}: {Error}", expected.Id, ProofCheckWords.Of(result.Verdict),
                ProofCheckWords.Of(result.Execution), ProofCheckMessages.Cut(result.FirstError));
            return ProofBenchmark.Unmeasured(result.Execution == ProofCheckExecution.Completed ? ProofBenchmark.WRONG : ProofBenchmark.FAILED);
        }

        return ProofBenchmark.Rate(results.Count, results.Sum(result => result.Seconds), degree, watch.Elapsed);
    }

    private static IReadOnlyList<ProofLeanItem> Items(string folder, int rounds)
    {
        var set = ProofBenchmarkItems.ALL;
        var options = ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData { HardCapSeconds = HARD_CAP_SECONDS });
        return [.. Enumerable.Range(0, set.Count * rounds).Select(index =>
        {
            var item = set[index % set.Count];
            var entry = new ProofItemData { Index = index, Id = item.Id, Challenge = item.Challenge, Solution = item.Solution };
            return ProofCheckItem.Of(entry, options.MaxHeartbeats).Lean(folder, options, ProofConfirmPolicy.STANDARD.Set, ProofPackageTaskCheck.MEMORY_CAP);
        })];
    }

    /// <summary>The results in the items' order: through pooled processes where the profile has them, each in a fresh one otherwise, as a package's are.</summary>
    private static IReadOnlyList<ProofCheckResult> Run(ProofNode node, ProofLeanSetup setup, string folder, IReadOnlyList<ProofLeanItem> items, int degree, CancellationToken token)
    {
        if (setup.Repl.Length > 0)
        {
            var run = node.Lean.Pool(setup, items, new ProofPoolOptions { Degree = degree, Folder = Path.Combine(folder, "pool"), MemoryCap = ProofPackageTaskCheck.MEMORY_CAP }, token);
            return [.. run.Rows.OrderBy(row => row.Index).Select(row => row.Result)];
        }

        var results = new ProofCheckResult[items.Count];
        ProofNodePlaces.Run(items.Count, degree, (index, ending) =>
        {
            results[index] = node.Lean.Check(setup, items[index], ending);
            ProofNodeFolders.Remove(items[index].Folder);
        }, token);
        return results;
    }

    #endregion
}
