using System.Collections;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OutWit.Controller.AI.Proof.Delivery;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Node;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;

namespace OutWit.Controller.AI.Proof.Tests.Node;

/// <summary>
/// The engine with in-process nodes: the modules a package needs (<see cref="ProofRigModules.ENGINE"/>)
/// loaded by the engine's own plugin loader, nodes of their own ids, a blob store of files and a temp
/// storage shared by the host and the nodes (or a store for each side and a link between them), and the
/// nodes' log, which is kept. Packages are sent by a
/// script, as a run sends them: references go out, references come back. When a job the rig runs ends,
/// every variable of it is held to being kept by a server as it is (<see cref="AssertKept"/>).
/// </summary>
internal sealed class ProofEngineRig : IDisposable
{
    #region Constants

    /// <summary>The in-process nodes of a rig that is told no other number.</summary>
    public const int NODES = 2;

    /// <summary>The folder of the scripts the controller comes with.</summary>
    public const string SCRIPTS = "Proof/OutWit.Controller.AI.Proof/Scripts";

    private const string CHECK = "Job:ProofCheckShare(ProofBatchCollection:packages) { ProofResultBatchCollection:results = Grid.ForEach(package in packages) => Proof.CheckBatch(package); }";
    private const string EXPORT = "Job:ProofExportShare(ProofBatchCollection:packages) { ProofResultBatchCollection:results = Grid.ForEach(package in packages) => Proof.ChallengeExport(package); }";
    private const string CONFIRM = "Job:ProofConfirmShare(ProofBatchCollection:packages) { ProofResultBatchCollection:results = Grid.ForEach(package in packages) => Proof.ConfirmBatch(package); }";
    private const string PREPARE = "Job:ProofPrepare(String:profile) { ProofPreparation:result = Proof.PrepareProfile(profile); }";
    private const string DIAGNOSTICS = "Job:ProofDiagnostics() { ProofRuntimeDiagnostics:result = Proof.RuntimeDiagnostics(); }";

    #endregion

    #region Fields

    private IWitProcessingTask? m_started;

    #endregion

    #region Constructors

    /// <summary>Starts the engine and its nodes.</summary>
    /// <param name="root">The folder of everything the host has: the blobs, and the temp storage, where the store of profiles lies.</param>
    /// <param name="nodes">The in-process nodes.</param>
    /// <param name="linked">Whether the nodes stand behind a link, with a blob store of their own (<see cref="ProofTestBlobLink"/>).</param>
    public ProofEngineRig(string root, int nodes = NODES, bool linked = false)
    {
        Root = root;
        Modules = ProofRigModules.Stage("engine", ProofRigModules.ENGINE);
        Temp = new ProofTestTempStorage(TempOf(root));
        Blobs = new ProofTestBlobService(Path.Combine(root, "blobs"));
        Link = linked ? new ProofTestBlobLink(Blobs, Path.Combine(root, "away")) : null;
        Node.Reload(useIsolatedContext: false, logger: Log, moduleFolder: Modules, configureServices: services => Configure(services, Link?.Away ?? Blobs));
        Nodes = new ProofTestNodesManager(Node, nodes) { Link = Link };
        Engine.Reload(useIsolatedContext: false, logger: Log, moduleFolder: Modules, configureServices: services =>
        {
            Configure(services, Blobs);
            services.AddSingleton<IWitNodesManager>(Nodes);
        });
    }

    #endregion

    #region Functions

    /// <summary>The root of the host's temp storage, where the store of profiles lies.</summary>
    /// <param name="root">The folder of everything the host has.</param>
    /// <returns>The folder.</returns>
    public static string TempOf(string root)
    {
        return Path.Combine(root, "temp");
    }

    /// <summary>Checks packages of items on the nodes.</summary>
    /// <param name="packages">Their references.</param>
    /// <returns>An answer for each.</returns>
    public Task<List<ProofResultBatchData>> CheckAsync(params ProofBatchData[] packages)
    {
        return ShareAsync(CHECK, packages);
    }

    /// <summary>Exports packages of challenges on the nodes.</summary>
    /// <param name="packages">Their references.</param>
    /// <returns>An answer for each.</returns>
    public Task<List<ProofResultBatchData>> ExportAsync(params ProofBatchData[] packages)
    {
        return ShareAsync(EXPORT, packages);
    }

    /// <summary>Confirms packages of exports on the nodes.</summary>
    /// <param name="packages">Their references.</param>
    /// <returns>An answer for each.</returns>
    public Task<List<ProofResultBatchData>> ConfirmAsync(params ProofBatchData[] packages)
    {
        return ShareAsync(CONFIRM, packages);
    }

    /// <summary>
    /// Hands one package to a node as a server does: an activity, its variables, and the name of what comes
    /// back. The engine's local host stops a job after 300 seconds, which a server's host does not do, and a
    /// node takes longer for a package of real proofs.
    /// </summary>
    /// <param name="activity">The activity's name.</param>
    /// <param name="package">The package's reference.</param>
    /// <returns>The node's answer.</returns>
    public async Task<ProofResultBatchData> HandAsync(string activity, ProofBatchData package)
    {
        var job = Engine.Compile($"Job:ProofPackage(ProofBatch:package) {{ ProofResultBatch:result = {activity}(package); }}");
        job.UpdateParameters(package);
        var (status, variables) = await Node.Process(Guid.NewGuid(), job.Activities.Single(), job.Variables, ["result"]);
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        return (ProofResultBatchData)variables.Single().Value!;
    }

    /// <summary>Makes the profile ready.</summary>
    /// <param name="profile">The profile's id.</param>
    /// <returns>What it took.</returns>
    public Task<ProofPreparationData> PrepareAsync(string profile)
    {
        return RunAsync<ProofPreparationData>(PREPARE, "result", profile);
    }

    /// <summary>Asks what the controller carries.</summary>
    /// <returns>The diagnostics.</returns>
    public Task<ProofRuntimeDiagnosticsData> DiagnosticsAsync()
    {
        return RunAsync<ProofRuntimeDiagnosticsData>(DIAGNOSTICS, "result");
    }

    /// <summary>Starts a job of packages of items whose end is the caller's to wait for, and which <see cref="CancelAsync"/> cancels.</summary>
    /// <param name="packages">Their references.</param>
    /// <returns>How the job ended.</returns>
    public async Task<IWitProcessingStatus> StartAsync(params ProofBatchData[] packages)
    {
        var job = Engine.Compile(CHECK);
        var task = Engine.ScheduleProcessing(job);
        var ended = new TaskCompletionSource<IWitProcessingStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        task.ProcessingFinished += (_, _) => ended.SetResult(task.Status!);
        m_started = task;
        task.Run(packages.ToList());

        var status = await ended.Task;
        AssertKept(job.Variables);
        return status;
    }

    /// <summary>
    /// Cancels the job that was started as a server does: on the host, so that the work of a node that says it was
    /// cancelled goes to no other, and on the nodes. The job then ends at once and its nodes a moment later; a package that
    /// was on its way begins after its node was told, so they are told until every one has ended.
    /// </summary>
    /// <param name="patience">How long the nodes may take.</param>
    /// <returns>Whether every package that was given has ended.</returns>
    public async Task<bool> CancelAsync(TimeSpan patience)
    {
        Interlocked.Exchange(ref m_started, null)?.Cancel();

        var watch = Stopwatch.StartNew();
        while (true)
        {
            Cancel();
            if (Nodes.Ended.Count == Nodes.Given.Count)
                return true;

            if (watch.Elapsed > patience)
                return false;

            await Task.Delay(20);
        }
    }

    /// <summary>Tells the nodes of every job they were given work of that it is cancelled, and the host of none.</summary>
    public void Cancel()
    {
        foreach (var job in Nodes.Jobs.Keys)
            Node.Cancel(job);
    }

    /// <summary>Runs one of the scripts the controller comes with, read from its folder, to its end.</summary>
    /// <param name="name">The script's name, without its ending.</param>
    /// <param name="parameters">The job's parameters.</param>
    /// <returns>How the job ended, and its variables.</returns>
    public Task<(IWitProcessingStatus Status, IWitVariablesCollection Variables)> ScriptAsync(string name, params object[] parameters)
    {
        return TextAsync(ScriptOf(name), parameters);
    }

    /// <summary>The text of one of the scripts the controller comes with.</summary>
    /// <param name="name">The script's name, without its ending.</param>
    /// <returns>The text.</returns>
    public string ScriptOf(string name)
    {
        return File.ReadAllText(Path.Combine(ProofTestPaths.SolutionRoot(), SCRIPTS, name + ".wit"));
    }

    /// <summary>Runs a script to its end; whatever the end, every variable of the job is held to being kept by a server as it is.</summary>
    /// <param name="script">Its text.</param>
    /// <param name="parameters">The job's parameters.</param>
    /// <returns>How the job ended, and its variables.</returns>
    public async Task<(IWitProcessingStatus Status, IWitVariablesCollection Variables)> TextAsync(string script, params object[] parameters)
    {
        var job = Engine.Compile(script);
        return (await EndAsync(job, parameters), job.Variables);
    }

    /// <summary>
    /// Holds every variable of a job that ended to being kept by a server as it is: written by the type its value has
    /// and read back the same (<see cref="ProofJobSnapshot"/>). A server saves a job's variables when the job ends, and
    /// one it cannot write leaves the job unsaved.
    /// </summary>
    /// <param name="variables">The job's variables.</param>
    public void AssertKept(IWitVariablesCollection variables)
    {
        ProofJobSnapshot.AssertKept(variables);
    }

    /// <summary>Holds what came back, and everything the nodes logged, to naming no folder, no user and no machine.</summary>
    /// <param name="texts">What came back.</param>
    public void AssertNoLeak(IEnumerable<string?> texts)
    {
        ProofNodeLeaks.AssertNone(Root, texts.Concat(Log.Lines.Select(line => line.Text).Where(line => line.Contains("Proof", StringComparison.Ordinal))));
    }

    private void Configure(IServiceCollection services, ProofTestBlobService blobs)
    {
        services.AddSingleton<IWitBlobService>(blobs);
        services.AddSingleton<IWitTempStorage>(Temp);
    }

    private async Task<List<ProofResultBatchData>> ShareAsync(string script, ProofBatchData[] packages)
    {
        var results = await RunAsync<object>(script, "results", packages.ToList());
        var answers = ((IEnumerable)results).OfType<ProofResultBatchData>().ToList();
        Assert.That(answers.Select(answer => answer.Ticket), Is.EquivalentTo(packages.Select(package => ProofTickets.IsWellFormed(package.Ticket) ? package.Ticket : "")), "one answer for each package, with its ticket");
        return answers;
    }

    private async Task<T> RunAsync<T>(string script, string variable, params object[] parameters)
    {
        var job = Engine.Compile(script);
        var status = await EndAsync(job, parameters);
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        return (T)job.Variables[variable].Value!;
    }

    private async Task<IWitProcessingStatus> EndAsync(IWitJob job, params object[] parameters)
    {
        var status = await Engine.ScheduleAndWaitAsync(job, parameters);
        AssertKept(job.Variables);
        return status;
    }

    #endregion

    #region IDisposable

    /// <summary>The next node asked for is the machine's own again.</summary>
    public void Dispose()
    {
        ProofNode.Give(null);
    }

    #endregion

    #region Properties

    /// <summary>The node every in-process node runs on.</summary>
    public IWitEngineNode Node { get; } = WitEngineNodeSdk.Instance;

    /// <summary>The engine host.</summary>
    public IWitEngine Engine { get; } = WitEngineSdk.Instance;

    /// <summary>The nodes, as the host sees them.</summary>
    public ProofTestNodesManager Nodes { get; }

    /// <summary>The blobs: the host's, and the nodes' too unless they stand behind a link.</summary>
    public ProofTestBlobService Blobs { get; }

    /// <summary>The link the nodes stand behind; null: they have the host's blobs.</summary>
    public ProofTestBlobLink? Link { get; }

    /// <summary>The temp storage.</summary>
    public ProofTestTempStorage Temp { get; }

    /// <summary>What the host and the nodes logged.</summary>
    public ProofTestLogger Log { get; } = new();

    /// <summary>The folder the modules were loaded from.</summary>
    public string Modules { get; }

    /// <summary>The folder of everything the host has.</summary>
    public string Root { get; }

    #endregion
}
