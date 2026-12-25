using System.Collections.Concurrent;
using MemoryPack;
using OutWit.Controller.AI.Proof.Certify;
using OutWit.Controller.AI.Proof.Model;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Data.Variables;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// In-process "nodes" over one node SDK: real task building and serialization, no network. Each
/// node has an id of its own, so copies of a package (<c>Grid.Replicas</c>) go to different ones.
/// A share whose activity allows it is started all at once, as the client starts it. A test can have
/// a node return something else than the work gave (<see cref="Returned"/>) or leave with its share
/// (<see cref="Leaves"/>); the server sees a node by what it returns, and so do the tests. A node given a
/// package of a <c>replay</c> answers what the test says (<see cref="Answer"/>) instead of doing the work, when the
/// test says anything: the package reaches it as it travels, and the answer comes back as it travels.
/// </summary>
internal sealed class ProofTestNodesManager : IWitNodesManager
{
    #region Fields

    private readonly IWitEngineNode m_node;

    private int m_shares;

    private int m_fanOuts;

    #endregion

    #region Constructors

    /// <summary>Makes the nodes.</summary>
    /// <param name="node">The in-process node every one of them runs on.</param>
    /// <param name="nodes">How many.</param>
    public ProofTestNodesManager(IWitEngineNode node, int nodes)
    {
        m_node = node;
        CompatibleNodes = Enumerable.Range(0, nodes).Select(_ => (IWitEngineActivityNode)new ProofTestActivityNode()).ToList();
    }

    #endregion

    #region IWitNodesManager

    /// <inheritdoc />
    public Task<IReadOnlyList<IWitEngineActivityNode>> GetCompatibleNodes<TActivity>(IWitProcessingOptions options)
        where TActivity : IWitActivity
    {
        return GetCompatibleNodes(typeof(TActivity), options);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<IWitEngineActivityNode>> GetCompatibleNodes(Type activityType, IWitProcessingOptions options)
    {
        // A fan-out asks once for its nodes, also when it has nothing to send.
        Interlocked.Increment(ref m_fanOuts);
        return Task.FromResult(CompatibleNodes);
    }

    /// <inheritdoc />
    public Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> Process(Guid nodeId, Guid jobId, IWitActivity activity, IWitVariablesCollection pool, IReadOnlyList<string> returnVariables)
    {
        Given.Enqueue(nodeId);
        return RunAsync(nodeId, jobId, activity, pool, returnVariables);
    }

    /// <inheritdoc />
    public async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> ProcessBatch(Guid nodeId, Guid jobId, IReadOnlyList<WitNodeTaskRequest> requests, bool canRunInParallelOnClient)
    {
        var allVariables = new List<IWitVariable>();
        IWitProcessingStatus? lastStatus = null;

        Interlocked.Increment(ref m_shares);
        foreach (var request in requests)
        {
            Given.Enqueue(nodeId);
            foreach (var package in request.Pool.Select(variable => variable.Value).OfType<ProofBatchData>())
                Packages.Enqueue(package);
        }

        Asked?.Invoke(FanOuts);
        if (Leaves?.Invoke(Place(nodeId), FanOuts) == true)
            throw new ProofNodeGoneException();

        if (canRunInParallelOnClient)
        {
            var executions = await Task.WhenAll(requests.Select(request => RunAsync(nodeId, jobId, request.Activity, request.Pool, request.ReturnVariables)));
            foreach (var (status, variables) in executions)
            {
                lastStatus = status;
                allVariables.AddRange(variables);

                if (status.Result == WitProcessingResult.Failed)
                    return (status, allVariables);
            }

            return (lastStatus ?? throw new InvalidOperationException("No requests provided"), allVariables);
        }

        foreach (var request in requests)
        {
            var (status, variables) = await RunAsync(nodeId, jobId, request.Activity, request.Pool, request.ReturnVariables);
            lastStatus = status;
            allVariables.AddRange(variables);

            if (status.Result == WitProcessingResult.Failed)
                return (status, allVariables);
        }

        return (lastStatus ?? throw new InvalidOperationException("No requests provided"), allVariables);
    }

    #endregion

    #region Tools

    private async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> RunAsync(Guid nodeId, Guid jobId, IWitActivity activity, IWitVariablesCollection pool, IReadOnlyList<string> returnVariables)
    {
        Jobs[jobId] = true;
        if (Answer != null && pool.Select(variable => variable.Value).FirstOrDefault(value => ProofReplayBindings.TicketOfPackage(value) != null) is { } replay)
            return await AnswerAsync(nodeId, jobId, replay, returnVariables);

        Link?.Send(pool.Select(variable => variable.Value));
        var (status, variables) = await m_node.Process(jobId, activity, pool, returnVariables);
        Link?.Return(variables.Select(variable => variable.Value));
        Ended.Enqueue(status.Result);
        return Returned == null ? (status, variables) : (status, await ReturnedAsync(nodeId, pool, variables));
    }

    /// <summary>What a node returns, as the test has it: each result as it is or another, or none at all.</summary>
    private async Task<IReadOnlyList<IWitVariable>> ReturnedAsync(Guid nodeId, IWitVariablesCollection pool, IReadOnlyList<IWitVariable> variables)
    {
        var package = pool.Select(variable => variable.Value).OfType<ProofBatchData>().Single();
        var kept = new List<IWitVariable>();
        foreach (var variable in variables)
        {
            if (variable.Value is ProofResultBatchData result)
            {
                if (await Returned!(new ProofTestNodeWork(Place(nodeId), FanOuts, package, result)) is not { } returned)
                    continue;

                variable.SetValue(returned);
            }

            kept.Add(variable);
        }

        return kept;
    }

    /// <summary>
    /// What a node of the test answers to a package of a replay: what the test says of it, through the wire both ways, under
    /// the name the task asks for; nothing when the test says nothing comes back; a cancelled ending when the test's answer
    /// is cancelled, as a node told of the job's cancel ends.
    /// </summary>
    private async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> AnswerAsync(Guid nodeId, Guid jobId, object package, IReadOnlyList<string> returnVariables)
    {
        var status = new WitProcessingStatus(nodeId, jobId);
        object? answer;
        try
        {
            answer = await Answer!(new ProofTestReplayCopy(Place(nodeId), FanOuts, Travelled(package)!));
        }
        catch (OperationCanceledException)
        {
            Ended.Enqueue(WitProcessingResult.Cancelled);
            return (status.Cancelled(TimeSpan.Zero), []);
        }

        Ended.Enqueue(WitProcessingResult.Completed);
        IReadOnlyList<IWitVariable> variables = answer == null ? [] : [.. returnVariables.Select(name => (IWitVariable)new WitVariableObject(name, Travelled(answer)))];
        return (status.Completed(TimeSpan.Zero), variables);
    }

    /// <summary>A value as the other side reads it: written as it travels and read back, another object.</summary>
    private static object? Travelled(object value)
    {
        return MemoryPackSerializer.Deserialize(value.GetType(), MemoryPackSerializer.Serialize(value.GetType(), value));
    }

    private int Place(Guid nodeId)
    {
        return CompatibleNodes.Select(node => node.NodeId).ToList().IndexOf(nodeId);
    }

    #endregion

    #region Properties

    /// <summary>The nodes.</summary>
    public IReadOnlyList<IWitEngineActivityNode> CompatibleNodes { get; }

    /// <summary>The link the nodes stand behind; null: they and the host have one blob store.</summary>
    public ProofTestBlobLink? Link { get; init; }

    /// <summary>What a node returns for a package it worked on; null: what the work gave. Given null the package's answer is lost.</summary>
    public Func<ProofTestNodeWork, Task<ProofResultBatchData?>>? Returned { get; set; }

    /// <summary>
    /// What a node answers to a package of a replay instead of working on it: the answer (null: nothing of it comes back),
    /// or a cancel, which ends the copy as a node told of the job's cancel ends it; null: a node works on every package.
    /// </summary>
    public Func<ProofTestReplayCopy, Task<object?>>? Answer { get; set; }

    /// <summary>Told of every share a node is given, by its fan-out, before the node starts on it.</summary>
    public Action<int>? Asked { get; set; }

    /// <summary>Whether a node, by its place, leaves with the share it was just given of a fan-out; null: none does.</summary>
    public Func<int, int, bool>? Leaves { get; set; }

    /// <summary>The fan-outs a script started since the manager was made.</summary>
    public int FanOuts => Volatile.Read(ref m_fanOuts);

    /// <summary>Shares given to a node since the manager was made.</summary>
    public int Shares => Volatile.Read(ref m_shares);

    /// <summary>The node each activity was given to, in order.</summary>
    public ConcurrentQueue<Guid> Given { get; } = new();

    /// <summary>The packages given to a node, each as often as it was.</summary>
    public ConcurrentQueue<ProofBatchData> Packages { get; } = new();

    /// <summary>The jobs a node was given work of: what a host cancels on it.</summary>
    public ConcurrentDictionary<Guid, bool> Jobs { get; } = new();

    /// <summary>How each activity on a node ended, as the host is told.</summary>
    public ConcurrentQueue<WitProcessingResult> Ended { get; } = new();

    #endregion
}
