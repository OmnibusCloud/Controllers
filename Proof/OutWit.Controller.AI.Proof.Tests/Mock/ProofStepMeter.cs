using System.Diagnostics;
using System.Globalization;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// What each step of a run costs the process it runs in: its time, what it allocates, and the most it holds. A thread
/// of its own reads the managed heap while a step runs: as it stands every few milliseconds, garbage included, and
/// several times a second after a full collection, which is what the step really holds and what a bound can be put on.
/// Both are over what was held when the step began. The collections are part of the step's time.
/// </summary>
internal sealed class ProofStepMeter
{
    #region Constants

    private const int MEBIBYTE = 1024 * 1024;
    private const int EVERY_MS = 5;
    private const int LIVE_EVERY = 40;

    #endregion

    #region Functions

    /// <summary>Runs a step and keeps what it cost.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="work">The step.</param>
    /// <returns>When it is done.</returns>
    public async Task RunAsync(string name, Func<Task> work)
    {
        var before = GC.GetTotalMemory(forceFullCollection: true);
        var allocated = GC.GetTotalAllocatedBytes(precise: true);
        var ended = false;
        long heap = 0, live = 0;
        var thread = new Thread(() =>
        {
            for (var at = 1; !Volatile.Read(ref ended); at++)
            {
                heap = Math.Max(heap, GC.GetTotalMemory(forceFullCollection: false) - before);
                if (at % LIVE_EVERY == 0)
                    live = Math.Max(live, GC.GetTotalMemory(forceFullCollection: true) - before);

                Thread.Sleep(EVERY_MS);
            }
        }) { IsBackground = true, Name = "proof-step-meter", Priority = ThreadPriority.AboveNormal };
        var watch = Stopwatch.StartNew();
        thread.Start();
        try
        {
            await work();
        }
        finally
        {
            watch.Stop();
            Volatile.Write(ref ended, true);
            thread.Join();
        }

        Steps.Add((name, watch.Elapsed, live, heap, GC.GetTotalAllocatedBytes(precise: true) - allocated));
    }

    /// <summary>Writes what every step cost, a line each, into the test's log.</summary>
    public void Write()
    {
        foreach (var (name, time, live, heap, allocated) in Steps)
        {
            TestContext.Out.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{name,-24} {time.TotalSeconds,8:F2} s   holds {live / MEBIBYTE,6:N0} MiB   heap {heap / MEBIBYTE,6:N0} MiB   allocates {allocated / MEBIBYTE,8:N0} MiB"));
        }
    }

    #endregion

    #region Properties

    /// <summary>What every step cost: its time, the most it held, the most the heap had, and what it allocated.</summary>
    public List<(string Name, TimeSpan Time, long Live, long Heap, long Allocated)> Steps { get; } = [];

    #endregion
}
