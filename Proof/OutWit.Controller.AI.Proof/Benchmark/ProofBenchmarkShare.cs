using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Benchmark;

/// <summary>
/// Measures a machine at an activity by a share of a run in small: packages of a fixed set, made as the host makes them
/// and worked on by the code that works on a job's (<see cref="ProofPackageTask{TEntry}"/>), all of them given to the
/// node at once, as Grid gives a machine its share, and timed by the clock on the wall.
/// <para>
/// Nothing of a package's cost is reckoned, so nothing of it can be left out: the profile's import, by every pooled
/// process of a package and by every fresh program; the path the package takes by its size and the machine's degree; the
/// shares the admission really gives, and the wait for them; what the machine's memory and, on Windows, its commit do to
/// programs that run beside each other; a program the machine ended and that ran once more; the export of every accepted
/// item, packed; the last entries, which some of the processes wait for. A rate made of the programs' own seconds had
/// none of the first five and too little of the sixth, and a machine where those weigh most, a small one, was dealt more
/// than its part of a run.
/// </para>
/// <para>
/// What fails a package fails the measurement, and nothing else does. The options are a run's defaults, so an entry has the caps it
/// would have. A package the node does not work on says why, and that is the measurement's reason. An entry without an
/// answer is work a run would give to another machine: the rate counts the answered ones, as long as they are more than half.
/// Only another answer than every machine must give is no rate at all.
/// </para>
/// <para>
/// Making the profile ready is no part of it. A measurement ends after <see cref="BUDGET"/>: a machine that was not done
/// by then has the rate of what it had finished.
/// </para>
/// </summary>
/// <typeparam name="TEntry">What an entry of the packages is.</typeparam>
/// <typeparam name="TRow">What a row of their answers is.</typeparam>
internal abstract class ProofBenchmarkShare<TEntry, TRow>
    where TEntry : class
    where TRow : class
{
    #region Constants

    /// <summary>How long a measurement serves another activity of the same work: longer than the client takes from one to the other.</summary>
    public static readonly TimeSpan SHARED_FOR = TimeSpan.FromMinutes(30);

    /// <summary>The most time a measurement takes once the profile is ready.</summary>
    public static readonly TimeSpan BUDGET = TimeSpan.FromMinutes(10);

    #endregion

    #region Fields

    private readonly TimeSpan m_budget;

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the measurement of a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="budget">The most time it takes; null: <see cref="BUDGET"/>.</param>
    protected ProofBenchmarkShare(ProofNode node, ILogger logger, TimeSpan? budget)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(logger);

        Node = node;
        Logger = logger;
        m_budget = budget ?? BUDGET;
    }

    #endregion

    #region Functions

    /// <summary>
    /// Measures the node, or gives what it was measured at a moment ago. The machine is asked first, and one that cannot
    /// hold a process of the work fetches nothing.
    /// </summary>
    /// <param name="folder">A folder for the measurement, which the caller removes.</param>
    /// <param name="token">Cancels it.</param>
    /// <returns>The rate, or the unmeasured result with why.</returns>
    /// <exception cref="OperationCanceledException">It was cancelled; nothing of it runs any more.</exception>
    public async Task<WitBenchmarkResult> MeasureAsync(string folder, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(folder);

        if (Node.Measured(Work, SHARED_FOR) is { } measured)
            return measured;

        var asked = Node.Admission.Ask(Share);
        if (asked.Degree == 0)
            return ProofBenchmark.Unmeasured(asked.Reason);

        // Held to the end: every package finds it ready.
        using var profile = await PrepareAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (!profile.IsReady)
            return ProofBenchmark.Unmeasured(ProofNodeFaults.Of(profile, Use).Message);

        // Asked again: the preparation may have taken minutes.
        var degree = Math.Max(1, Node.Admission.Ask(Share).Degree);
        using var end = CancellationTokenSource.CreateLinkedTokenSource(token);
        end.CancelAfter(m_budget);
        try
        {
            return await MeasureAsync(profile.Setup!, folder, degree, token, end.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return ProofBenchmark.Unmeasured(ProofBenchmark.SLOW);
        }
    }

    /// <summary>
    /// The entries of one whole package of the fixed set.
    /// </summary>
    /// <param name="setup">The profile.</param>
    /// <param name="blobs">Where what they name is stored.</param>
    /// <param name="folder">A folder for what is made for them.</param>
    /// <param name="token">Cancels it.</param>
    /// <returns>The entries, <see cref="ProofBenchmarkCut.PACKAGE"/> of them; none when they could not be made, which is in the log.</returns>
    /// <exception cref="OperationCanceledException">It was cancelled.</exception>
    protected abstract Task<IReadOnlyList<TEntry>> EntriesAsync(ProofLeanSetup setup, IWitBlobService blobs, string folder, CancellationToken token);

    /// <summary>What works on a package.</summary>
    /// <param name="blobs">The blobs.</param>
    /// <returns>The task of a job's package.</returns>
    protected abstract ProofPackageTask<TEntry> TaskOf(IWitBlobService blobs);

    /// <summary>An entry's index.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The index.</returns>
    protected abstract int IndexOf(TEntry entry);

    /// <summary>
    /// Judges a row.
    /// </summary>
    /// <param name="entry">The entry it answers.</param>
    /// <param name="row">The row.</param>
    /// <returns>What it is worth, and what it says, for the log.</returns>
    protected abstract (ProofBenchmarkJudgement Judgement, string Said) Judge(TEntry entry, TRow row);

    #endregion

    #region Tools

    private async Task<ProofProfileAnswer> PrepareAsync(CancellationToken token)
    {
        using (await Node.TurnAsync(token).ConfigureAwait(false))
            return await Node.PrepareAsync(Use, null, Logger, token).ConfigureAwait(false);
    }

    /// <summary>Makes the packages, works on them and keeps the rate. The caller's token cancels it; the other one does too, and when the time is over.</summary>
    private async Task<WitBenchmarkResult> MeasureAsync(ProofLeanSetup setup, string folder, int degree, CancellationToken token, CancellationToken end)
    {
        var blobs = new ProofBenchmarkBlobs(Path.Combine(folder, "blobs"));
        var entries = await EntriesAsync(setup, blobs, folder, end).ConfigureAwait(false);
        if (entries.Count == 0)
            return ProofBenchmark.Unmeasured(ProofBenchmark.FAILED);

        var packages = new List<(ProofBatchData Package, IReadOnlyList<TEntry> Entries)>();
        foreach (var size in ProofBenchmarkCut.Of(degree, Least))
        {
            IReadOnlyList<TEntry> given = [.. entries.Take(size)];
            packages.Add((await ProofPackages.PublishAsync(blobs, folder, Entries, Verification, given, IndexOf, ProofCheckOptionsRules.Resolve(new ProofCheckOptionsData())).ConfigureAwait(false), given));
        }

        var result = await RunAsync(packages, blobs, folder, degree, token, end).ConfigureAwait(false);
        if (result.Iterations > 0)
            Node.Remember(Work, result);

        return result;
    }

    /// <summary>
    /// Works on the packages, all at once, and says the rate: of every answer, or, when the time was over first, of what was
    /// finished by then.
    /// </summary>
    private async Task<WitBenchmarkResult> RunAsync(IReadOnlyList<(ProofBatchData Package, IReadOnlyList<TEntry> Entries)> packages, ProofBenchmarkBlobs blobs, string folder, int degree,
        CancellationToken token, CancellationToken end)
    {
        var entries = packages.Sum(package => package.Entries.Count);
        var share = Guid.NewGuid();
        var progress = packages.Select(package => ProofNodeProgress.Enter(share, Work, package.Entries.Count, null, NullLogger.Instance)).ToList();
        var watch = Stopwatch.StartNew();
        try
        {
            var answers = await Task.WhenAll(packages.Select((package, at) => Task.Run(() =>
            {
                var own = Path.Combine(folder, $"package-{at}");
                Directory.CreateDirectory(own);
                return TaskOf(blobs).RunAsync(package.Package, own, progress[at], end);
            }, CancellationToken.None))).ConfigureAwait(false);

            var elapsed = watch.Elapsed;
            return await RateAsync([.. packages.Zip(answers, (package, answer) => (package.Entries, answer))], blobs, elapsed, degree).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            // Every package shares the one picture.
            var finished = Math.Min(entries, progress[0].Finished);
            Logger.LogWarning("Proof: the benchmark was ended after {Seconds:F0} s: {Finished} of {Entries} entries were finished", watch.Elapsed.TotalSeconds, finished, entries);
            return finished > 0 ? ProofBenchmark.Rate(finished, entries, watch.Elapsed, degree) : ProofBenchmark.Unmeasured(ProofBenchmark.SLOW);
        }
        finally
        {
            foreach (var package in progress)
                package.Leave(0);
        }
    }

    /// <summary>The rate of the answers, or why there is none.</summary>
    private async Task<WitBenchmarkResult> RateAsync(IReadOnlyList<(IReadOnlyList<TEntry> Entries, ProofResultBatchData Answer)> packages, ProofBenchmarkBlobs blobs, TimeSpan elapsed, int degree)
    {
        var (right, entries, fault) = (0, 0, "");
        foreach (var (given, answer) in packages)
        {
            entries += given.Count;
            if (answer.FaultCode.Length > 0)
            {
                fault = answer.FaultMessage;
                continue;
            }

            var rows = ProofPackageReader.Read<TRow>(await blobs.GetLocalPathAsync(answer.ResultsBlobId).ConfigureAwait(false), Rows, answer.ResultCount, ProofPackageCodec.MAX_ROW_FRAME_BYTES);
            foreach (var (entry, row) in given.Zip(rows))
            {
                var (judgement, said) = Judge(entry, row);
                if (judgement == ProofBenchmarkJudgement.Right)
                {
                    right++;
                    continue;
                }

                Logger.LogWarning("Proof: the benchmark's entry {Entry}: {Said}", IndexOf(entry), said);
                if (judgement == ProofBenchmarkJudgement.Wrong)
                    return ProofBenchmark.Unmeasured(ProofBenchmark.WRONG);
            }
        }

        return 2 * right > entries ? ProofBenchmark.Rate(right, entries, elapsed, degree) : ProofBenchmark.Unmeasured(fault.Length > 0 ? fault : ProofBenchmark.FAILED);
    }

    #endregion

    #region Properties

    /// <summary>What the activity does: what its measurement is kept under.</summary>
    protected abstract ProofNodeWork Work { get; }

    /// <summary>What the profile is needed for.</summary>
    protected abstract ProofProfileUse Use { get; }

    /// <summary>What is asked of a node.</summary>
    protected abstract string Verification { get; }

    /// <summary>What the packages hold.</summary>
    protected abstract ProofPackageKind Entries { get; }

    /// <summary>What an answer to one holds.</summary>
    protected abstract ProofPackageKind Rows { get; }

    /// <summary>What one process of the work may hold; 0: the profile.</summary>
    protected abstract long Share { get; }

    /// <summary>The fewest entries the machine is measured with.</summary>
    protected virtual int Least => ProofBenchmarkCut.HALF;

    /// <summary>The node.</summary>
    protected ProofNode Node { get; }

    /// <summary>The node's log.</summary>
    protected ILogger Logger { get; }

    #endregion
}
