using System.Collections;
using System.Collections.Concurrent;
using System.Text.Json;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Controller.AI.Proof.Replay;
using OutWit.Controller.AI.Proof.Tests.Mock;
using OutWit.Controller.AI.Proof.Tests.Node;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Certify;

/// <summary>
/// <c>ProofReplay</c> end to end in one process: the script of the controller's folder, the module as the engine's own
/// loader loads it, the real Grid, and machines of their own ids whose Lean is stood in for by the drive's machines
/// (<see cref="ProofReplayDrive"/>). Every copy a machine is given is answered as the drive answers it, honestly unless
/// the test says otherwise for a round, a package and a copy; the package reaches the machine and the answer comes back
/// as they travel, and Grid binds the answer to its package. What comes out is read as a lab reads it: by the job's
/// variables and the documents' blobs, every document held to its schema and all of them to each other.
/// </summary>
internal sealed class ProofReplayHost : IDisposable
{
    #region Constants

    /// <summary>The script.</summary>
    public const string SCRIPT = "ProofReplay";

    /// <summary>The machines of a host that is told no other number: three, so that a package sent again finds three.</summary>
    public const int MACHINES = 3;

    /// <summary>The variables the script keeps what the machines returned in, each emptied before the job ends.</summary>
    private static readonly IReadOnlyList<string> RETURNED = ["made", "exported", "exports", "replayed", "verified"];

    #endregion

    #region Fields

    private readonly string m_root;
    private readonly ConcurrentDictionary<int, string> m_rounds = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, (object Package, List<int> Machines)>> m_sent = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource m_cancel = new();
    private readonly TaskCompletionSource m_held = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private string? m_hold;

    #endregion

    #region Constructors

    /// <summary>Starts an engine and its machines.</summary>
    /// <param name="machines">How many.</param>
    public ProofReplayHost(int machines = MACHINES)
    {
        m_root = Path.Combine(Path.GetTempPath(), "proof-replay-host-" + Guid.NewGuid().ToString("N"));
        Engine = new ProofEngineRig(m_root, machines);
        Drive = new ProofReplayDrive(Engine.Blobs);
        Engine.Nodes.Answer = AnswerAsync;
    }

    #endregion

    #region Functions

    /// <summary>Runs the script over a submission.</summary>
    /// <param name="submission">The blobs of its manifest, its challenge and its project.</param>
    /// <param name="options">The options; null: the defaults.</param>
    /// <returns>How the job ended, and its variables.</returns>
    public Task<(IWitProcessingStatus Status, IWitVariablesCollection Variables)> StartAsync((Guid Manifest, Guid Challenge, Guid Project) submission,
        ProofReplayOptionsData? options = null)
    {
        return Engine.ScriptAsync(SCRIPT, submission.Manifest, submission.Challenge, submission.Project, options ?? new ProofReplayOptionsData());
    }

    /// <summary>Runs the script to its end and reads its documents.</summary>
    /// <param name="submission">The blobs of its manifest, its challenge and its project.</param>
    /// <param name="options">The options; null: the defaults.</param>
    /// <returns>The certificate; every document is held to its schema, all of them to each other, and to naming no machine.</returns>
    public async Task<JsonElement> RunAsync((Guid Manifest, Guid Challenge, Guid Project) submission, ProofReplayOptionsData? options = null)
    {
        var (status, variables) = await StartAsync(submission, options);
        Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
        foreach (var name in RETURNED)
            Assert.That((IEnumerable)variables[name].Value!, Is.Empty, $"what the machines returned is not left in '{name}'");

        Documents = ProofReplayCertify.ALL.ToDictionary(word => word, word => Read(variables, word), StringComparer.Ordinal);
        var certificate = ProofReplayHeld.Hold(Documents);
        NamesNoMachine();
        return certificate;
    }

    /// <summary>
    /// Starts the script, holds every copy of one round on its machine until the job is cancelled, and cancels the job
    /// once one is held: on the host, and then on the machines, whose held copies end cancelled.
    /// </summary>
    /// <param name="submission">The blobs of its manifest, its challenge and its project.</param>
    /// <param name="round">The round whose copies are held.</param>
    /// <param name="patience">How long anything may take.</param>
    /// <param name="options">The options; null: the defaults.</param>
    /// <returns>How the job ended, and its variables.</returns>
    public async Task<(IWitProcessingStatus Status, IWitVariablesCollection Variables)> CancelAsync((Guid Manifest, Guid Challenge, Guid Project) submission, string round,
        TimeSpan patience, ProofReplayOptionsData? options = null)
    {
        m_hold = round;
        var job = Engine.Engine.Compile(Engine.ScriptOf(SCRIPT));
        var task = Engine.Engine.ScheduleProcessing(job);
        var ended = new TaskCompletionSource<IWitProcessingStatus>(TaskCreationOptions.RunContinuationsAsynchronously);
        task.ProcessingFinished += (_, _) => ended.TrySetResult(task.Status!);
        task.Run(submission.Manifest, submission.Challenge, submission.Project, options ?? new ProofReplayOptionsData());

        var first = await Task.WhenAny(m_held.Task, ended.Task, Task.Delay(patience));
        Assert.That(first, Is.SameAs(m_held.Task), $"a copy of '{round}' reached a machine before the job ended");

        task.Cancel();
        m_cancel.Cancel();
        var status = await ended.Task.WaitAsync(patience);
        Engine.AssertKept(job.Variables);
        return (status, job.Variables);
    }

    /// <summary>The packages a round sent, each once.</summary>
    /// <param name="round">The round's word, as the script names it.</param>
    /// <returns>The packages, as the machines read them.</returns>
    public IReadOnlyList<object> Sent(string round)
    {
        return m_sent.TryGetValue(round, out var sent) ? [.. sent.Values.Select(copies => copies.Package)] : [];
    }

    /// <summary>The machines each package of a round went to, a place in the pool for every copy.</summary>
    /// <param name="round">The round's word, as the script names it.</param>
    /// <returns>For each package, its machines.</returns>
    public IReadOnlyList<IReadOnlyList<int>> Machines(string round)
    {
        if (!m_sent.TryGetValue(round, out var sent))
            return [];

        return [.. sent.Values.Select(copies =>
        {
            lock (copies.Machines)
                return (IReadOnlyList<int>)[.. copies.Machines];
        })];
    }

    #endregion

    #region Tools

    /// <summary>
    /// What a machine answers to a copy: the drive's word for the copy's round, its package and the copy's place among the
    /// copies of that package, in the order they reached a machine. A copy of the held round waits for the cancel.
    /// </summary>
    private async Task<object?> AnswerAsync(ProofTestReplayCopy copy)
    {
        var round = RoundOf(copy);
        var ticket = ProofReplayBindings.TicketOfPackage(copy.Package) ?? "";
        var copies = m_sent.GetOrAdd(round, _ => new ConcurrentDictionary<string, (object, List<int>)>(StringComparer.Ordinal)).GetOrAdd(ticket, _ => (copy.Package, []));
        int place;
        lock (copies.Machines)
        {
            place = copies.Machines.Count;
            copies.Machines.Add(copy.Node);
        }

        if (round == m_hold)
        {
            m_held.TrySetResult();
            await Task.Delay(Timeout.Infinite, m_cancel.Token);
        }

        return Drive.Answer?.Invoke(round, copy.Package, place) is { } said ? said.Result : await Drive.HonestAsync(copy.Package, place);
    }

    /// <summary>The round of a copy: its package's step, the round sent again when an earlier fan-out sent that step's first round.</summary>
    private string RoundOf(ProofTestReplayCopy copy)
    {
        var step = copy.Package switch
        {
            ProofProfileRequestData => ProofReplayStep.PROFILE,
            ProofChallengePackageData => ProofReplayStep.CHALLENGE,
            ProofCompiledPackageData { Verification: ProofResultWords.EXPORT_COMPILED } => ProofReplayStep.EXPORT,
            ProofCompiledPackageData => ProofReplayStep.MODULES,
            _ => ProofReplayStep.FULL
        };

        return m_rounds.GetOrAdd(copy.FanOut, fanOut => m_rounds.Any(known => known.Key < fanOut && known.Value == step.Word) ? step.Word + ProofReplayStep.AGAIN : step.Word);
    }

    private JsonElement Read(IWitVariablesCollection variables, string word)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(Engine.Blobs.PathOf((Guid)variables[word].Value!)));
        return document.RootElement.Clone();
    }

    /// <summary>Holds the documents and everything that was logged to naming no machine, no folder, no ticket and no blob.</summary>
    private void NamesNoMachine()
    {
        var texts = Documents.Values.Select(document => document.GetRawText()).ToList();
        Engine.AssertNoLeak(texts);
        var nodes = Engine.Nodes.CompatibleNodes.SelectMany(node => new[] { node.NodeId.ToString("D"), node.NodeId.ToString("N") }).ToList();
        Assert.That(texts.SelectMany(text => nodes.Where(node => text.Contains(node, StringComparison.OrdinalIgnoreCase))), Is.Empty);
    }

    #endregion

    #region IDisposable

    /// <summary>Ends the machines and removes everything they left.</summary>
    public void Dispose()
    {
        m_cancel.Cancel();
        Engine.Dispose();
        Drive.Dispose();
        m_cancel.Dispose();
        try
        {
            Directory.Delete(m_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    #endregion

    #region Properties

    /// <summary>The engine, its blobs and its machines.</summary>
    public ProofEngineRig Engine { get; }

    /// <summary>What the machines answer: honest unless its <see cref="ProofReplayDrive.Answer"/> says otherwise.</summary>
    public ProofReplayDrive Drive { get; }

    /// <summary>The documents of the last run that ended, by their words.</summary>
    public IReadOnlyDictionary<string, JsonElement> Documents { get; private set; } = new Dictionary<string, JsonElement>();

    #endregion
}
