using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OutWit.Controller.AI.Proof.Degree;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Profile;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Node;

/// <summary>
/// What the controller has of the machine it runs on, one for the process: the store of toolchains and
/// profiles, the admission every program takes its share from, and the turns of packages. Every
/// activity and the benchmark go through it, so two packages never prepare a profile beside each other
/// or hold more of the machine than it has.
/// <para>
/// The store lies in the host's cache storage when it has one, which outlives the client, and in its
/// temp storage otherwise (<see cref="ProofProfileRootCache"/>, <see cref="ProofProfileRootTemp"/>); in the
/// system's temporary folder on a host that has neither.
/// </para>
/// </summary>
internal sealed class ProofNode
{
    #region Constants

    /// <summary>
    /// How many packages are at work at once: one, and the next, whose items take the shares the first one's
    /// last items leave. More would only wait beside them.
    /// </summary>
    public const int TURNS = 2;

    /// <summary>What the diagnostics add when a toolchain held has no second kernel.</summary>
    public const string NO_NANODA = "the toolchain held has no nanoda: Proof.Kernel cannot run here";

    private const string FALLBACK_FOLDER = "witai_proof";

    private static readonly ConcurrentDictionary<string, ProofNode> NODES = new(StringComparer.Ordinal);

    #endregion

    #region Fields

    private static ProofNodeSettings? m_given;

    private readonly ProofProfileSet? m_set;
    private readonly ProofProfileFetcher m_fetcher;
    private readonly IProofProfileTools? m_tools;
    private readonly Func<string, long>? m_free;
    private readonly ProofProfilePreparation m_preparation;
    private readonly SemaphoreSlim m_turns = new(TURNS, TURNS);
    private readonly ConcurrentDictionary<ProofNodeWork, Tuple<WitBenchmarkResult, long>> m_measured = new();

    #endregion

    #region Constructors

    /// <summary>
    /// Makes a node over a store's folder.
    /// </summary>
    /// <param name="root">Gives the folder.</param>
    /// <param name="settings">What stands in for the machine's and the controller's own; null: nothing does.</param>
    public ProofNode(IProofProfileRoot root, ProofNodeSettings? settings = null)
    {
        Store = new ProofProfileStore(root);
        Admission = settings?.Admission ?? (settings?.Machine is { } machine ? new ProofDegreeAdmission(machine) : ProofDegreeAdmission.Shared);
        Lean = settings?.Lean ?? new ProofNodeLean(Admission);
        Machine = settings?.Machine ?? ProofDegreeMachine.Current;
        Free = settings?.Free ?? ProofProfileDisk.Free;
        Retries = settings?.Retries;
        Means = settings?.Means ?? (() => ProofReplayProbe.Read(Store.Folder));
        KernelProgram = settings?.KernelProgram;
        ComparatorProgram = settings?.ComparatorProgram;
        Programs = settings?.Programs ?? ProofProfilePrograms.Of;
        Releases = settings?.Releases;
        m_set = settings?.Set ?? ProofProfileSet.Check(ProofProfilePlatforms.Current);
        m_fetcher = new ProofProfileFetcher(settings?.Fetch);
        m_tools = settings?.Tools;
        m_free = settings?.Free;
        m_preparation = new ProofProfilePreparation(m_set, Store, m_fetcher, m_tools, m_free);
    }

    #endregion

    #region Functions

    /// <summary>
    /// The node of a host: the same one for every activity of a process whose host gives the same folder.
    /// </summary>
    /// <param name="services">The host's services; null: none.</param>
    /// <param name="logger">Told when the host's cache storage gave no folder.</param>
    /// <returns>The node.</returns>
    public static ProofNode Of(IServiceProvider? services, ILogger logger)
    {
        var root = RootOf(services, logger);
        var settings = Volatile.Read(ref m_given);
        return settings == null
            ? NODES.GetOrAdd(root.Folder, _ => new ProofNode(root))
            : settings.Nodes.GetOrAdd(root.Folder, _ => new ProofNode(root, settings));
    }

    /// <summary>
    /// Puts something in the place of the machine's figures, the pins or the toolchain's programs for every
    /// node asked for from now on: what a test of the activities through the engine does, whose adapters
    /// the engine makes.
    /// </summary>
    /// <param name="settings">What stands in; null: nothing does any more.</param>
    internal static void Give(ProofNodeSettings? settings)
    {
        Volatile.Write(ref m_given, settings);
    }

    /// <summary>
    /// Waits for a package's turn to work. Packages are fetched ahead of it and take their turns in the
    /// order they asked.
    /// </summary>
    /// <param name="token">The job's token.</param>
    /// <returns>The turn, to be disposed when the package's work is over.</returns>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    public async Task<IDisposable> TurnAsync(CancellationToken token)
    {
        await m_turns.WaitAsync(token).ConfigureAwait(false);
        return new ProofNodeTurn(m_turns);
    }

    /// <summary>
    /// Makes a profile ready for a use, or finds it held, and says in the node's log what it did.
    /// </summary>
    /// <param name="use">What it is for.</param>
    /// <param name="progress">Hears how it goes; null: nobody does.</param>
    /// <param name="logger">The node's log.</param>
    /// <param name="token">Cancels it.</param>
    /// <returns>The profile with a hold on it, or why there is none.</returns>
    public Task<ProofProfileAnswer> PrepareAsync(ProofProfileUse use, IProofProfileProgress? progress, ILogger logger, CancellationToken token)
    {
        return PrepareAsync(m_preparation, use, progress, logger, token);
    }

    /// <summary>
    /// Makes ready what a project's compiled files of a revision are exported and replayed with, or finds it held:
    /// the revision's toolchain and library (a replay profile's, or the <c>check</c> profile's), and the pinned
    /// toolchain with the program of the statement check.
    /// </summary>
    /// <param name="replay">The replay profile; null: the revision is the <c>check</c> profile's.</param>
    /// <param name="progress">Hears how it goes; null: nobody does.</param>
    /// <param name="logger">The log the preparation's report goes to.</param>
    /// <param name="token">Cancels the preparation.</param>
    /// <returns>The profile with a hold on it, or why there is none.</returns>
    public Task<ProofProfileAnswer> PrepareAsync(ProofProfileReplay? replay, IProofProfileProgress? progress, ILogger logger, CancellationToken token)
    {
        return PrepareAsync(new ProofProfilePreparation(m_set?.With(replay), Store, m_fetcher, m_tools, m_free), ProofProfileUse.Compiled, progress, logger, token);
    }

    /// <summary>
    /// Makes ready what a replay profile is made with, or finds it held: the revision's toolchain alone, and the portable
    /// git where the machine has none. The disk is asked for the whole work: what the tool writes in the job's
    /// folder and the library that is put into the store after it, too.
    /// </summary>
    /// <param name="replay">The revision's release.</param>
    /// <param name="needsGit">Whether the machine has no git of its own.</param>
    /// <param name="folder">The job's folder.</param>
    /// <param name="progress">Hears how it goes; null: nobody does.</param>
    /// <param name="logger">The log the preparation's report goes to.</param>
    /// <param name="token">Cancels the preparation.</param>
    /// <returns>The toolchain with a hold on it, or why there is none.</returns>
    public Task<ProofProfileAnswer> PrepareMakingAsync(ProofProfileReplay replay, bool needsGit, string folder, IProofProfileProgress? progress, ILogger logger, CancellationToken token)
    {
        var work = new ProofProfileWork(folder, ProofProfileMathlib.DISK, ProofProfileDisk.IsShared(folder, Store.Folder));
        return PrepareAsync(new ProofProfilePreparation(m_set?.With(replay, needsGit), Store, m_fetcher, m_tools, m_free, work), ProofProfileUse.Make, progress, logger, token);
    }

    /// <summary>
    /// Keeps what the machine was measured at for the next activity of the same work.
    /// </summary>
    /// <param name="work">The work.</param>
    /// <param name="result">The rate.</param>
    internal void Remember(ProofNodeWork work, WitBenchmarkResult result)
    {
        m_measured[work] = Tuple.Create(result, Stopwatch.GetTimestamp());
    }

    /// <summary>
    /// What the machine was measured at, when that is not long ago.
    /// </summary>
    /// <param name="work">The work.</param>
    /// <param name="within">How long ago at most.</param>
    /// <returns>The rate; null: it was not measured, or too long ago.</returns>
    internal WitBenchmarkResult? Measured(ProofNodeWork work, TimeSpan within)
    {
        return m_measured.TryGetValue(work, out var measured) && Stopwatch.GetElapsedTime(measured.Item2) <= within ? measured.Item1 : null;
    }

    /// <summary>
    /// What the controller of this process carries and can do now, without a path or a name. The sandbox
    /// is the one a verification of the full stage runs in here (<c>bwrap</c> or <c>none</c>); its problem
    /// says in fixed words why there is none, how the caps hold where they are not a systemd scope's, and
    /// whether a toolchain held lacks the second kernel. A <c>check</c> runs Lean without a sandbox on
    /// every machine: the documents say so.
    /// </summary>
    /// <returns>The diagnostics.</returns>
    public ProofRuntimeDiagnosticsData Diagnostics()
    {
        var diagnostics = ProofProfileFacts.Read(Store, Machine());
        var means = Means();
        var problems = new List<string>();
        if (means.Problem() is { Length: > 0 } problem)
            problems.Add(problem);

        if (Store.Held().Any(held => held.Record.Kind == ProofProfilePartKind.Toolchain
                                     && !File.Exists(ProofKernelRun.Program(new OutWit.Controller.AI.Proof.Lean.ProofLeanSetup { Root = held.Files }))))
            problems.Add(NO_NANODA);

        diagnostics.Sandbox = means.Sandbox;
        diagnostics.SandboxProblem = string.Join("; ", problems);
        return diagnostics;
    }

    #endregion

    #region Tools

    /// <summary>Runs a preparation, and says in the node's log what it did.</summary>
    private static async Task<ProofProfileAnswer> PrepareAsync(ProofProfilePreparation preparation, ProofProfileUse use, IProofProfileProgress? progress, ILogger logger, CancellationToken token)
    {
        var answer = await preparation.RunAsync(progress, token, use).ConfigureAwait(false);
        foreach (var line in answer.Report.Lines())
            logger.LogInformation("Proof: the profile: {Line}", line);

        if (!answer.IsReady && answer.Fault != ProofProfileFault.Cancelled)
            logger.LogWarning("Proof: the profile is not held: {Fault}: {Reason}", answer.Fault, answer.Reason);

        return answer;
    }

    private static IProofProfileRoot RootOf(IServiceProvider? services, ILogger logger)
    {
        var problem = "";
        if (services != null && ProofProfileRootCache.Of(services, out problem) is { } cache)
            return cache;

        if (problem.Length > 0)
            logger.LogWarning("Proof: the host's cache storage gave no folder ({Problem}); the temp storage is used, and the profile is fetched again in every life of the client", problem);

        return new ProofProfileRootTemp(services?.GetService<IWitTempStorage>()?.RootPath ?? Path.Combine(Path.GetTempPath(), FALLBACK_FOLDER));
    }

    #endregion

    #region Properties

    /// <summary>The store of toolchains and profiles.</summary>
    public ProofProfileStore Store { get; }

    /// <summary>What a profile is made of here; null: nothing is pinned for the machine's platform.</summary>
    public ProofProfileSet? Set => m_set;

    /// <summary>The fetcher of the node's archives: one for the process, which keeps its connections.</summary>
    public ProofProfileFetcher Fetcher => m_fetcher;

    /// <summary>The toolchain's programs a preparation runs: the toolchain's own, or what stands in for them.</summary>
    public IProofProfileTools Tools => m_tools ?? new ProofProfileTools();

    /// <summary>What every program of the controller takes its share of the machine from.</summary>
    public ProofDegreeAdmission Admission { get; }

    /// <summary>Reads the machine's figures now.</summary>
    public Func<ProofDegreeMachine> Machine { get; }

    /// <summary>The free bytes of a folder's disk; below 0 when the system does not say.</summary>
    public Func<string, long> Free { get; }

    /// <summary>The waits between the attempts of a blob's transfer; null: the transfer's own.</summary>
    public IReadOnlyList<TimeSpan>? Retries { get; }

    /// <summary>What the node runs of the toolchain on a package's entries.</summary>
    public IProofNodeLean Lean { get; }

    /// <summary>What the machine puts around a verification's tree, found by its probes and kept a while.</summary>
    public Func<ProofReplayMeans> Means { get; }

    /// <summary>The program in the second kernel's place, and its first arguments; null: the toolchain's nanoda.</summary>
    public IReadOnlyList<string>? KernelProgram { get; }

    /// <summary>The program in lake's place for a verification's comparator, and its first arguments; null: the toolchain's lake.</summary>
    public IReadOnlyList<string>? ComparatorProgram { get; }

    /// <summary>Finds the git and the curl a profile is made with, given a folder of the caller's own.</summary>
    public Func<string, CancellationToken, ProofProfilePrograms> Programs { get; }

    /// <summary>Where a Lean release is described when a profile is made; null: GitHub's API.</summary>
    public string? Releases { get; }

    #endregion
}
