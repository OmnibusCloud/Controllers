using System.Diagnostics;

namespace OutWit.Controller.AI.Proof.Processes;

/// <summary>
/// Runs one program under the controller's caps and says how it ended: its standard output read
/// line by line within bounds while it runs, standard error read alongside (neither pipe can fill
/// and stall the program), the wall-clock cap and the memory cap watched, the whole process tree
/// ended on a cap or a cancel and again when the program has ended (so nothing it started runs
/// on), the peak memory of the tree kept. A cap that acted is recorded by the runner itself:
/// the program's exit code never decides it.
/// </summary>
internal static class ProofProcessRunner
{
    #region Constants

    private static readonly TimeSpan POLL = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan KILL_GRACE = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan DRAIN = TimeSpan.FromSeconds(10);

    #endregion

    #region Functions

    /// <summary>
    /// Runs a program to its end, or to a cap, or to a cancel.
    /// </summary>
    /// <param name="request">What to run, and its caps.</param>
    /// <param name="sink">What takes the lines of standard output.</param>
    /// <param name="token">Cancels the run: the tree is ended and the run says so.</param>
    /// <returns>How the run ended.</returns>
    /// <exception cref="ArgumentNullException">The request or the sink is null.</exception>
    public static ProofProcessResult Run(ProofProcessRequest request, IProofProcessSink sink, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(sink);

        return Run(request, new ProofProcessLines(sink, request.LineCap, request.OutputCap), token);
    }

    /// <summary>
    /// Runs a program to its end, or to a cap, or to a cancel, its standard output read by a pump
    /// of the caller's (a file of what it wrote, for a program whose output is its result).
    /// </summary>
    /// <param name="request">What to run, and its caps.</param>
    /// <param name="pump">What reads standard output to its end; its own bound holds, not the request's.</param>
    /// <param name="token">Cancels the run: the tree is ended and the run says so.</param>
    /// <returns>How the run ended.</returns>
    /// <exception cref="ArgumentNullException">The request or the pump is null.</exception>
    public static ProofProcessResult Run(ProofProcessRequest request, IProofProcessPump pump, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(pump);

        var watch = Stopwatch.StartNew();
        ProofProcessTree tree;
        try
        {
            tree = ProofProcessTree.Start(request);
        }
        catch (ProofProcessStartException exception)
        {
            return new ProofProcessResult { Ending = ProofProcessEnding.NotStarted, StartError = exception.Message };
        }

        using (tree)
        {
            var tail = new ProofProcessTail(request.ErrorTail);
            var output = Task.Factory.StartNew(() => pump.Pump(tree.Output), TaskCreationOptions.LongRunning);
            var errors = Task.Factory.StartNew(() => tail.Pump(tree.Errors), TaskCreationOptions.LongRunning);

            var ours = Watch(tree, request, watch, token, out var sampled);
            var seconds = watch.Elapsed.TotalSeconds;

            // The program has ended: the platform's last record of its caps is read while it is
            // there, and whatever the program started and left is ended too, so the pipes close.
            request.Meter?.Ended(tree);
            tree.Kill();
            request.Meter?.Sweep();
            if (!Task.WaitAll([output, errors], DRAIN))
            {
                tree.Output.Dispose();
                tree.Errors.Dispose();
                Task.WaitAll([output, errors], DRAIN);
            }

            ours ??= ProofProcessStops.First(false, tree.MemoryCapActed || request.Meter?.CapActed == true, false);
            return new ProofProcessResult
            {
                Ending = ProofProcessStops.Of(ours, tree.Signal),
                ExitCode = tree.ExitCode,
                Signal = tree.Signal,
                Seconds = seconds,
                PeakMemory = Math.Max(Math.Max(sampled, tree.PeakMemory), request.Meter?.Peak ?? 0),
                OutputBytes = pump.Bytes,
                OutputDropped = pump.Dropped,
                ErrorTail = tail.Text
            };
        }
    }

    #endregion

    #region Tools

    /// <summary>
    /// Watches the tree until its program ends: ends the tree on a cap or a cancel, and samples
    /// the tree's memory. When several stops are seen at one look, the first of the cancel, the
    /// memory cap and the wall cap decides (<see cref="ProofProcessStops"/>).
    /// </summary>
    /// <returns>The cap or the cancel that ended the tree; null when the program ended by itself.</returns>
    private static ProofProcessEnding? Watch(ProofProcessTree tree, ProofProcessRequest request, Stopwatch watch, CancellationToken token, out long peak)
    {
        ProofProcessEnding? ours = null;
        var killedAt = TimeSpan.Zero;
        var nextSample = TimeSpan.Zero;
        peak = 0;
        while (!tree.HasExited())
        {
            var now = watch.Elapsed;
            if (ours == null)
            {
                var over = false;
                if (now >= nextSample)
                {
                    nextSample = now + request.SampleEvery;
                    var memory = request.Meter?.Sample(tree) ?? tree.SampleMemory();
                    peak = Math.Max(peak, memory);
                    over = request.MemoryCap > 0 && memory > request.MemoryCap;
                }

                ours = ProofProcessStops.First(token.IsCancellationRequested, over || tree.MemoryCapActed || request.Meter?.CapActed == true, now >= request.WallCap);
                if (ours != null)
                {
                    killedAt = now;
                    tree.Kill();
                    request.Meter?.Sweep();
                }
            }
            else if (now - killedAt > KILL_GRACE)
            {
                // A tree that does not end after its kill is left to the disposal, which kills it again.
                break;
            }

            Thread.Sleep(POLL);
        }

        return ours;
    }

    #endregion
}
