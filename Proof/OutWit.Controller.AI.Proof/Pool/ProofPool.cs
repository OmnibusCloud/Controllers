using System.Collections.Concurrent;
using System.Diagnostics;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;

namespace OutWit.Controller.AI.Proof.Pool;

/// <summary>
/// The pool path of a <c>check</c>: a set of assembled items run through long-lived Lean
/// processes, each of which imports the profile once and then answers one item after another
/// (the community read-eval-print loop, <c>leanprover-community/repl</c>, built against the
/// profile's toolchain). Where the import costs seconds (Windows, macOS), this is what makes a
/// batch fast: on the golden set a pool does 56-60 items a minute where fresh processes do 16-35.
/// <para>
/// Every item's text is the fresh path's, and its answer is read by the fresh path's reader and
/// classifier (<see cref="ProofPoolReplProtocol"/>). Items do not see each other: each runs in the
/// environment the import left, never in one an earlier item changed; and each has a nonce of its
/// own, which its report must repeat. The places of the pool (<see cref="ProofPoolSlot"/>) share one
/// queue of the items, each holding one Lean process at a time; a pooled process is recycled by
/// a rule of items and memory, and one whose turn at an item fails (a crash, the watchdog, the
/// memory cap, an answer without a result) is ended, the item runs again once in a fresh process,
/// and the run goes on. No item is lost or given two results: each has exactly one row, which
/// says the path that gave it. Once an import of the package has passed its cap, the items no
/// imported process takes have a row without an answer. A cancel ends every process's whole tree.
/// </para>
/// </summary>
internal static class ProofPool
{
    #region Functions

    /// <summary>
    /// Runs items through the pool.
    /// </summary>
    /// <param name="setup">The toolchain, the search path (with the controller's own module) and the pooled program.</param>
    /// <param name="items">The items, assembled as for the fresh path.</param>
    /// <param name="options">How many processes at once, where, when to recycle them, their caps.</param>
    /// <param name="token">Cancels the run: every process's tree is ended, and the items without a result get a cancelled row.</param>
    /// <returns>A row for every item, in the items' order, and what the run did.</returns>
    /// <exception cref="ArgumentNullException">The setup, the items or the options are null.</exception>
    /// <exception cref="ArgumentException">The setup names no pooled program, or the options no folder.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The degree is below 1.</exception>
    public static ProofPoolRun Run(ProofLeanSetup setup, IReadOnlyList<ProofLeanItem> items, ProofPoolOptions options, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrEmpty(setup.Repl, nameof(setup));
        ArgumentException.ThrowIfNullOrEmpty(options.Folder, nameof(options));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Degree, 1);

        Directory.CreateDirectory(options.Folder);
        var watch = Stopwatch.StartNew();
        var rows = new ProofPoolRow?[items.Count];
        var queue = new ConcurrentQueue<int>(Enumerable.Range(0, items.Count));
        var stats = new ProofPoolStats();
        var places = Math.Max(1, Math.Min(options.Degree, items.Count));
        var tasks = Enumerable.Range(0, places)
            .Select(slot => new ProofPoolSlot(slot, setup, items, options, queue, rows, stats))
            .Select(slot => Task.Factory.StartNew(() => slot.Run(token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default))
            .ToArray();
        Task.WaitAll(tasks);

        // A cancel leaves items untaken, and so does a package that begins no import any more: those have no answer from this machine.
        var cancelled = token.IsCancellationRequested;
        for (var index = 0; index < rows.Length; index++)
        {
            if (rows[index] != null)
                continue;

            var row = cancelled
                ? new ProofPoolRow { Index = index, Result = ProofPoolSlot.Cancelled(), Path = ProofPoolPath.Pool, Ending = ProofPoolEnding.Cancelled }
                : new ProofPoolRow { Index = index, Result = ProofLeanRun.NotAdmitted(ProofDegreeShare.GivenUp(ProofLeanImports.GIVEN_UP)), Path = ProofPoolPath.Fresh, Ending = ProofPoolEnding.NotImported };
            rows[index] = row;
            stats.Done(row, 0);
            if (!cancelled)
                options.Progress?.Done(row);
        }

        return new ProofPoolRun { Rows = rows.Select(row => row!).ToList(), Stats = stats, Seconds = watch.Elapsed.TotalSeconds };
    }

    #endregion
}
