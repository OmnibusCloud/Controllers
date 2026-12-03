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
/// machine holds, all of them at once, as a package goes: through pooled processes, and then those of the
/// set that are exported once more, each in a fresh process that writes its module, and exported from it.
/// The two weigh otherwise from machine to machine (a fresh process reads the library anew, a pooled one
/// computes), and a package has both. Every verdict must be the set's own. The machine is asked first, and
/// one that cannot hold a process of the profile fetches nothing.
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

        // The pool's cap holds for its items: one with a cap of its own would run in a fresh process.
        var items = Items(folder, degree, 0);
        var options = new ProofPoolOptions { Degree = degree, Folder = Path.Combine(folder, "pool"), MemoryCap = ProofPackageTaskCheck.MEMORY_CAP };
        var rows = node.Lean.Pool(setup, items, options, token).Rows.OrderBy(row => row.Index).ToList();
        token.ThrowIfCancellationRequested();
        ProofNodeFolders.Remove(options.Folder);

        foreach (var row in rows)
        {
            var expected = set[row.Index % set.Count];
            var result = row.Result;
            if (result.Verdict == expected.Verdict)
                continue;

            logger.LogWarning("Proof: the benchmark's item {Item} came to {Verdict}, {Execution}: {Error}", expected.Id, ProofCheckWords.Of(result.Verdict),
                ProofCheckWords.Of(result.Execution), ProofCheckMessages.Cut(result.FirstError));
            return ProofBenchmark.Unmeasured(result.Execution == ProofCheckExecution.Completed ? ProofBenchmark.WRONG : ProofBenchmark.FAILED);
        }

        return Exports(node, setup, folder, degree, logger, token) is { } exports
            ? ProofBenchmark.Rate(rows.Count, rows.Sum(row => row.Result.Seconds) + exports, degree, watch.Elapsed)
            : ProofBenchmark.Unmeasured(ProofBenchmark.FAILED);
    }

    /// <summary>The seconds the set's exports took, each with the fresh run that writes its module; null when one was not made.</summary>
    private static double? Exports(ProofNode node, ProofLeanSetup setup, string folder, int degree, ILogger logger, CancellationToken token)
    {
        var set = ProofBenchmarkItems.ALL;
        IReadOnlyList<ProofLeanItem> items = [.. Items(folder, degree, ProofPackageTaskCheck.MEMORY_CAP).Where((_, index) => set[index % set.Count].IsExported)];
        var seconds = new double[items.Count];
        var failed = 0;
        ProofNodePlaces.Run(items.Count, degree, (at, ending) =>
        {
            var export = node.Lean.Again(setup, items[at], ending);
            ending.ThrowIfCancellationRequested();
            ProofNodeFolders.Remove(items[at].Folder);
            seconds[at] = export.Seconds + (export.Check?.Seconds ?? 0);
            if (export.IsExported)
                return;

            Interlocked.Increment(ref failed);
            logger.LogWarning("Proof: an item of the benchmark has no export: {Outcome}: {Reason}", export.Outcome, export.Reason);
        }, token);
        return failed > 0 ? null : seconds.Sum();
    }

    private static IReadOnlyList<ProofLeanItem> Items(string folder, int rounds, long memoryCap)
    {
        var set = ProofBenchmarkItems.ALL;
        var options = ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData { HardCapSeconds = HARD_CAP_SECONDS });
        return [.. Enumerable.Range(0, set.Count * rounds).Select(index =>
        {
            var item = set[index % set.Count];
            var entry = new ProofItemData { Index = index, Id = item.Id, Challenge = item.Challenge, Solution = item.Solution };
            return ProofCheckItem.Of(entry, options.MaxHeartbeats).Lean(folder, options, ProofConfirmPolicy.STANDARD.Set, memoryCap);
        })];
    }

    #endregion
}
