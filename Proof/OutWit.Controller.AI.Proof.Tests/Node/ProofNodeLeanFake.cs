using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using OutWit.Controller.AI.Proof.Benchmark;
using OutWit.Controller.AI.Proof.Challenge;
using OutWit.Controller.AI.Proof.Check;
using OutWit.Controller.AI.Proof.Confirm;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Lean;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Model.Export;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Pool;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Tests.Profile;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// The toolchain's programs in place of Lean's, for the tests of a node's work on packages: every item is
/// accepted unless the test says otherwise for its index, an export is a small text of its item, and a
/// confirmation compares its two. It keeps what it was asked for, takes shares of the admission as the real
/// ones do, and can hold every call until its token is cancelled.
/// </summary>
internal sealed class ProofNodeLeanFake : IProofNodeLean
{
    #region Constants

    /// <summary>The seconds every program is said to take.</summary>
    public const double SECONDS = 2;

    /// <summary>How long a held program waits to be ended: a cancel that never reaches it is a failure, not a test that never ends.</summary>
    private static readonly TimeSpan HELD = TimeSpan.FromMinutes(1);

    #endregion

    #region Fields

    private readonly ProofDegreeAdmission m_admission;
    private int m_running;
    private int m_most;

    #endregion

    #region Constructors

    /// <summary>Makes the programs.</summary>
    /// <param name="admission">What each takes its share from.</param>
    public ProofNodeLeanFake(ProofDegreeAdmission admission)
    {
        m_admission = admission;
    }

    #endregion

    #region Functions

    /// <summary>The text the stand-in writes as an export.</summary>
    /// <param name="what">What it is of.</param>
    /// <returns>The text.</returns>
    public static string ExportText(string what)
    {
        return string.Concat(Enumerable.Repeat($"{{\"export\":\"of {what}\"}}\n", 200));
    }

    /// <summary>An item's result.</summary>
    /// <param name="verdict">Its verdict.</param>
    /// <param name="execution">How its process ended.</param>
    /// <param name="cause">Why it has no verdict.</param>
    /// <param name="error">Its first error.</param>
    /// <param name="line">The error's line in the assembled text.</param>
    /// <param name="column">The error's column.</param>
    /// <returns>The result.</returns>
    public static ProofCheckResult Result(ProofCheckVerdict verdict, ProofCheckExecution execution = ProofCheckExecution.Completed, ProofCheckCause cause = ProofCheckCause.None,
        string error = "", int line = 0, int column = 0)
    {
        return new ProofCheckResult
        {
            Verdict = verdict,
            Execution = execution,
            Cause = cause,
            FirstError = error,
            FirstErrorLine = line,
            FirstErrorColumn = column,
            SolutionErrors = error.Length > 0 ? 1 : 0,
            ErrorKind = error.Length > 0 ? ProofCheckErrorKind.TacticFailed : ProofCheckErrorKind.None,
            Axioms = verdict == ProofCheckVerdict.Accepted ? ["propext", "Quot.sound", "Classical.choice", "propext"] : [],
            Name = "t",
            Lean = ProofProfilePins.LEAN_VERSION,
            SolutionHeartbeats = cause == ProofCheckCause.None ? 12_345 : null,
            Seconds = cause is ProofCheckCause.NotAdmitted or ProofCheckCause.NotStarted ? 0 : SECONDS,
            PeakMemory = 1 << 20
        };
    }

    #endregion

    #region IProofNodeLean

    /// <inheritdoc />
    public ProofPoolRun Pool(ProofLeanSetup setup, IReadOnlyList<ProofLeanItem> items, ProofPoolOptions options, CancellationToken token)
    {
        Pools.Enqueue(options);
        Setups.Enqueue(setup);
        OwnCaps += items.Count(item => item.MemoryCap > 0);
        var stats = new ProofPoolStats();
        var rows = new ProofPoolRow[items.Count];

        void Done(int at, ProofCheckResult result)
        {
            rows[at] = new ProofPoolRow
            {
                Index = at,
                Result = result,
                Path = ProofPoolPath.Pool,
                Ending = result.Execution switch
                {
                    ProofCheckExecution.Completed => ProofPoolEnding.Answered,
                    ProofCheckExecution.Timeout => ProofPoolEnding.TimedOut,
                    ProofCheckExecution.MemoryCap => ProofPoolEnding.MemoryCapped,
                    ProofCheckExecution.Cancelled => ProofPoolEnding.Cancelled,
                    _ => ProofPoolEnding.Exited
                }
            };
            stats.Done(rows[at], 0);
            options.Progress?.Done(rows[at]);
        }

        if (Costs is { } costs)
            Places(items, options.Degree, costs, Done, token);
        else
            Parallel.For(0, items.Count, new ParallelOptions { MaxDegreeOfParallelism = options.Degree }, at => Done(at, Check(items[at], default, token)));

        return new ProofPoolRun { Rows = rows, Stats = stats, Seconds = 1 };
    }

    /// <inheritdoc />
    public ProofCheckResult Check(ProofLeanSetup setup, ProofLeanItem item, CancellationToken token)
    {
        Checks.Enqueue(item);
        Setups.Enqueue(setup);
        return Check(item, Costs?.Fresh ?? default, token);
    }

    /// <inheritdoc />
    public ProofLeanExportResult Written(ProofLeanSetup setup, ProofLeanItem item, ProofCheckResult result, CancellationToken token)
    {
        Exporter(token);
        return Export(item, null);
    }

    /// <inheritdoc />
    public ProofLeanExportResult Again(ProofLeanSetup setup, ProofLeanItem item, CancellationToken token)
    {
        Agains.Enqueue(item);
        var again = Check(item, Costs?.Fresh ?? default, token);
        Exporter(token);
        return Export(item, again);
    }

    /// <inheritdoc />
    public ProofChallengeResult Challenge(ProofLeanSetup setup, ProofChallengeRequest request, CancellationToken token)
    {
        Challenges.Enqueue(request);
        var result = Run(ProofNodeLeanKind.Fresh, 0, Costs?.Fresh ?? default, token, () => (Challenged != null ? Challenged(request) : Judge?.Invoke(IndexOf(request.Folder))) ?? Result(ProofCheckVerdict.Accepted));
        Directory.CreateDirectory(request.Folder);
        Exporter(token);
        return new ProofChallengeResult
        {
            Key = request.Key,
            ExportKey = request.ExportKey,
            Verdict = result.Verdict,
            Execution = result.Execution,
            Cause = result.Cause,
            FirstError = result.FirstError,
            Errors = result.SolutionErrors,
            Seconds = result.Seconds,
            Export = result.Verdict == ProofCheckVerdict.Accepted ? Export(request.Folder, "challenge " + request.Challenge.Name, null) : null
        };
    }

    /// <inheritdoc />
    public ProofChallengeReplayResult ReplayChallenge(ProofLeanSetup revision, ProofChallengeReplayRequest request, CancellationToken token)
    {
        ReplayChallenges.Enqueue(request);
        Setups.Enqueue(revision);
        token.ThrowIfCancellationRequested();
        if (ReplayChallenged?.Invoke(request) is { } said)
            return said;

        // The export stands for the challenge's texts: two machines given the same challenge make the same bytes.
        Directory.CreateDirectory(request.Folder);
        var bytes = Encoding.UTF8.GetBytes(ExportText("challenge " + string.Join("|", request.Modules.Select(module => module.Sha256))));
        var path = Path.Combine(request.Folder, ProofChallengeReplay.FILE);
        File.WriteAllBytes(path, bytes);
        return new ProofChallengeReplayResult
        {
            Execution = ProofResultWords.COMPLETED,
            Path = path,
            Sha256 = ProofProfileSample.Digest(bytes),
            Bytes = bytes.Length,
            Precheck = new ProofExportCheckData { Verdict = ProofExportCodes.ACCEPTED, Sha256 = ProofProfileSample.Digest(bytes), Bytes = bytes.Length, Lines = 1 },
            Seconds = SECONDS,
            PeakMemory = 3 << 20
        };
    }

    /// <inheritdoc />
    public ProofConfirmResult Confirm(ProofLeanSetup setup, ProofConfirmRequest request, CancellationToken token)
    {
        Confirms.Enqueue(request);
        Setups.Enqueue(setup);
        if (Read != null)
            Read(File.ReadAllText(request.Solution.Path), File.ReadAllText(request.Challenge.Path));

        return Run(ProofNodeLeanKind.Confirm, request.Share, Costs?.Confirm ?? default, token, null) is { } ended
            ? Confirmed(request, ProofResultWords.UNDETERMINED, ProofCheckWords.Of(ended.Execution), ended.Cause == ProofCheckCause.NotAdmitted ? ProofResultWords.MEMORY_INSUFFICIENT : "")
            : Confirmation?.Invoke(request) ?? Confirmed(request, ProofResultWords.ACCEPTED, ProofResultWords.COMPLETED);
    }

    /// <inheritdoc />
    public ProofBenchmarkPair Pair(ProofLeanSetup setup, string folder, CancellationToken token)
    {
        Pairs++;
        if (PairProblem.Length > 0)
            return new ProofBenchmarkPair { Problem = PairProblem };

        Directory.CreateDirectory(folder);
        var challenge = Export(folder, "challenge", null);
        File.Move(challenge.Path, Path.Combine(folder, "challenge.ndjson"), overwrite: true);
        var solution = Export(folder, "solution", null);
        return new ProofBenchmarkPair
        {
            Challenge = new ProofConfirmExport { Path = Path.Combine(folder, "challenge.ndjson"), Sha256 = challenge.Sha256, Bytes = challenge.Bytes },
            Solution = new ProofConfirmExport { Path = solution.Path, Sha256 = solution.Sha256, Bytes = solution.Bytes }
        };
    }

    #endregion

    #region Tools

    /// <summary>A confirmation's result.</summary>
    /// <param name="request">The confirmation.</param>
    /// <param name="outcome">Its outcome.</param>
    /// <param name="execution">How the comparator ended.</param>
    /// <param name="refusal">Why there is none.</param>
    /// <returns>The result.</returns>
    public static ProofConfirmResult Confirmed(ProofConfirmRequest request, string outcome, string execution, string refusal = "")
    {
        return new ProofConfirmResult
        {
            Key = request.Key,
            Outcome = outcome,
            Execution = execution,
            Refusal = refusal,
            SolutionSha256 = request.Solution.Sha256,
            ChallengeSha256 = request.Challenge.Sha256,
            Seconds = SECONDS,
            PeakMemory = 2 << 20
        };
    }

    private ProofCheckResult Check(ProofLeanItem item, TimeSpan cost, CancellationToken token)
    {
        Directory.CreateDirectory(item.Folder);
        return Run(ProofNodeLeanKind.Fresh, 0, cost, token, () => Judge?.Invoke(IndexOf(item.Folder)) ?? Result(ProofCheckVerdict.Accepted))!;
    }

    /// <summary>The places of a pool as they spend a machine's time: each takes a share, imports, and answers items until none is left.</summary>
    private void Places(IReadOnlyList<ProofLeanItem> items, int degree, ProofNodeLeanCosts costs, Action<int, ProofCheckResult> done, CancellationToken token)
    {
        var queue = new ConcurrentQueue<int>(Enumerable.Range(0, items.Count));
        Task.WaitAll([.. Enumerable.Range(0, Math.Min(degree, items.Count)).Select(_ => Task.Factory.StartNew(() =>
        {
            Run(ProofNodeLeanKind.Import, 0, costs.Import, token, () =>
            {
                while (queue.TryDequeue(out var at))
                {
                    var start = Stopwatch.GetTimestamp();
                    done(at, token.WaitHandle.WaitOne(costs.Item)
                        ? Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Cancelled)
                        : Judge?.Invoke(IndexOf(items[at].Folder)) ?? Result(ProofCheckVerdict.Accepted));
                    Uses.Enqueue(new ProofNodeLeanUse(ProofNodeLeanKind.Item, start, Stopwatch.GetTimestamp()));
                }

                return Result(ProofCheckVerdict.Accepted);
            });
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default))]);

        while (queue.TryDequeue(out var left))
            done(left, Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Cancelled));
    }

    /// <summary>An exporter's share of the machine and its time, where programs take any.</summary>
    private void Exporter(CancellationToken token)
    {
        if (Costs is { } costs)
            Run(ProofNodeLeanKind.Export, 0, costs.Export, token, () => Result(ProofCheckVerdict.Accepted));
    }

    /// <summary>Takes a share, counts itself as running, waits its time and while the test holds the programs, and gives what was asked for; what ended it instead, when something did.</summary>
    private ProofCheckResult Run(ProofNodeLeanKind kind, long bytes, TimeSpan cost, CancellationToken token, Func<ProofCheckResult>? judge)
    {
        using var share = m_admission.Enter(bytes, token);
        if (!share.IsAdmitted)
        {
            return share.Outcome == ProofDegreeShareOutcome.Cancelled
                ? Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Cancelled)
                : Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Crashed, ProofCheckCause.NotAdmitted);
        }

        var start = Stopwatch.GetTimestamp();
        var running = Interlocked.Increment(ref m_running);
        InterlockedMost(running);
        try
        {
            Started.Release();
            if (Hold && !token.WaitHandle.WaitOne(HELD))
                throw new TimeoutException("nobody ended a held program");

            if (cost > TimeSpan.Zero)
                token.WaitHandle.WaitOne(cost);

            return token.IsCancellationRequested ? Result(ProofCheckVerdict.Undetermined, ProofCheckExecution.Cancelled) : judge?.Invoke()!;
        }
        finally
        {
            Interlocked.Decrement(ref m_running);
            Uses.Enqueue(new ProofNodeLeanUse(kind, start, Stopwatch.GetTimestamp()));
        }
    }

    private void InterlockedMost(int running)
    {
        int most;
        while (running > (most = Volatile.Read(ref m_most)) && Interlocked.CompareExchange(ref m_most, running, most) != most)
        {
        }
    }

    private ProofLeanExportResult Export(ProofLeanItem item, ProofCheckResult? again)
    {
        if (Unexported?.Invoke(IndexOf(item.Folder)) == true)
            return new ProofLeanExportResult { Outcome = ProofLeanExportOutcome.Refused, Reason = "the stand-in refuses it", Check = again };

        return Export(item.Folder, "item " + IndexOf(item.Folder).ToString(CultureInfo.InvariantCulture), again);
    }

    private static ProofLeanExportResult Export(string folder, string what, ProofCheckResult? again)
    {
        var bytes = Encoding.UTF8.GetBytes(ExportText(what));
        var path = Path.Combine(folder, ProofLeanExportRequest.DEFAULT_FILE);
        File.WriteAllBytes(path, bytes);
        return new ProofLeanExportResult
        {
            Outcome = ProofLeanExportOutcome.Exported,
            Path = path,
            Sha256 = ProofProfileSample.Digest(bytes),
            Bytes = bytes.Length,
            Seconds = SECONDS,
            PeakMemory = 3 << 20,
            Check = again
        };
    }

    /// <summary>The entry's index, which its folder is named by.</summary>
    private static int IndexOf(string folder)
    {
        return int.Parse(Path.GetFileName(folder).Split('-')[^1], CultureInfo.InvariantCulture);
    }

    #endregion

    #region Properties

    /// <summary>What an item or a challenge comes to, by its index; null: accepted.</summary>
    public Func<int, ProofCheckResult?>? Judge { get; set; }

    /// <summary>What a challenge comes to, when that is not for <see cref="Judge"/> to say: a whole run numbers its challenges anew.</summary>
    public Func<ProofChallengeRequest, ProofCheckResult?>? Challenged { get; set; }

    /// <summary>What a replay challenge's export comes to; null, or a null answer: exported, its bytes standing for the challenge's texts.</summary>
    public Func<ProofChallengeReplayRequest, ProofChallengeReplayResult?>? ReplayChallenged { get; set; }

    /// <summary>What a confirmation comes to; null: confirmed.</summary>
    public Func<ProofConfirmRequest, ProofConfirmResult>? Confirmation { get; set; }

    /// <summary>Is given the texts of a confirmation's candidate and challenge, as they lie on the disk.</summary>
    public Action<string, string>? Read { get; set; }

    /// <summary>Whether an accepted item has no export, by its index.</summary>
    public Func<int, bool>? Unexported { get; set; }

    /// <summary>Why the benchmark's pair is not made; empty: it is.</summary>
    public string PairProblem { get; set; } = "";

    /// <summary>The time the programs take; null: none.</summary>
    public ProofNodeLeanCosts? Costs { get; set; }

    /// <summary>Whether every program runs until its token is cancelled.</summary>
    public bool Hold { get; set; }

    /// <summary>Released once for every program that got its share.</summary>
    public SemaphoreSlim Started { get; } = new(0);

    /// <summary>The options of every run of the pool.</summary>
    public ConcurrentQueue<ProofPoolOptions> Pools { get; } = new();

    /// <summary>The items run in fresh processes.</summary>
    public ConcurrentQueue<ProofLeanItem> Checks { get; } = new();

    /// <summary>The items given to a pool with a memory cap of their own: each would run in a fresh process.</summary>
    public int OwnCaps { get; private set; }

    /// <summary>The items run again for their exports.</summary>
    public ConcurrentQueue<ProofLeanItem> Agains { get; } = new();

    /// <summary>The challenges.</summary>
    public ConcurrentQueue<ProofChallengeRequest> Challenges { get; } = new();

    /// <summary>The replay challenges asked for, in the order they were asked.</summary>
    public ConcurrentQueue<ProofChallengeReplayRequest> ReplayChallenges { get; } = new();

    /// <summary>The confirmations.</summary>
    public ConcurrentQueue<ProofConfirmRequest> Confirms { get; } = new();

    /// <summary>Every program that ran, in the order they ended.</summary>
    public ConcurrentQueue<ProofNodeLeanUse> Uses { get; } = new();

    /// <summary>The setups they ran with.</summary>
    public ConcurrentQueue<ProofLeanSetup> Setups { get; } = new();

    /// <summary>How often the benchmark's pair was made.</summary>
    public int Pairs { get; private set; }

    /// <summary>How many programs run now.</summary>
    public int Running => Volatile.Read(ref m_running);

    /// <summary>How many ran at once at the most.</summary>
    public int Most => Volatile.Read(ref m_most);

    #endregion
}
