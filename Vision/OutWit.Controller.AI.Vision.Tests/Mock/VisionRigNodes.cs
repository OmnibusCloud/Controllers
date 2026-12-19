using OutWit.Controller.Render.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Tests.Mock;

/// <summary>
/// The rig's in-process nodes over one node engine: real task building and serialization, no network. Each node has an
/// id of its own, so the copies of a chunk (<c>Grid.Replicas</c>) go to different ones, and runs its tasks one after
/// another, as a node runs <c>Render.FrameBatch.Annotated</c>. While a node runs a task the stand-in of Render's activity
/// knows which machine it is (<see cref="Current"/>). On the way back an answer the scenario lost is dropped, and a node
/// that answers twice puts a second answer of its share's first chunk, with blobs of its own, in place of the second
/// chunk's (<see cref="VisionRigScenario"/>). The tests see the nodes as the server does: by what they return.
/// </summary>
internal sealed class VisionRigNodes : IWitNodesManager
{
    #region Constants

    private static readonly AsyncLocal<int?> CURRENT = new();

    #endregion

    #region Fields

    private readonly IWitEngineNode m_node;

    private readonly IWitBlobService m_blobs;

    #endregion

    #region Constructors

    /// <summary>Makes the nodes.</summary>
    /// <param name="node">The in-process node engine every one of them runs on.</param>
    /// <param name="blobs">The blob store the host and the nodes share.</param>
    /// <param name="nodes">How many.</param>
    public VisionRigNodes(IWitEngineNode node, IWitBlobService blobs, int nodes)
    {
        m_node = node;
        m_blobs = blobs;
        CompatibleNodes = [.. Enumerable.Range(0, nodes).Select(_ => (IWitEngineActivityNode)new VisionRigNode())];
    }

    #endregion

    #region IWitNodesManager

    /// <inheritdoc />
    public Task<IReadOnlyList<IWitEngineActivityNode>> GetCompatibleNodes<TActivity>(IWitProcessingOptions options)
        where TActivity : IWitActivity
    {
        return Task.FromResult(CompatibleNodes);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<IWitEngineActivityNode>> GetCompatibleNodes(Type activityType, IWitProcessingOptions options)
    {
        return Task.FromResult(CompatibleNodes);
    }

    /// <inheritdoc />
    public async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> Process(Guid nodeId, Guid jobId, IWitActivity activity, IWitVariablesCollection pool,
        IReadOnlyList<string> returnVariables)
    {
        var (status, variables) = await RunAsync(nodeId, jobId, activity, pool, returnVariables);
        return (status, await ReturnedAsync(nodeId, variables));
    }

    /// <inheritdoc />
    public async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> ProcessBatch(Guid nodeId, Guid jobId, IReadOnlyList<WitNodeTaskRequest> requests,
        bool canRunInParallelOnClient)
    {
        var all = new List<IWitVariable>();
        IWitProcessingStatus? last = null;
        foreach (var request in requests)
        {
            var (status, variables) = await RunAsync(nodeId, jobId, request.Activity, request.Pool, request.ReturnVariables);
            last = status;
            all.AddRange(variables);

            if (status.Result == WitProcessingResult.Failed)
                return (status, all);
        }

        return (last ?? throw new InvalidOperationException("No requests provided"), await ReturnedAsync(nodeId, all));
    }

    #endregion

    #region Tools

    private async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> RunAsync(Guid nodeId, Guid jobId, IWitActivity activity, IWitVariablesCollection pool,
        IReadOnlyList<string> returnVariables)
    {
        var previous = CURRENT.Value;
        CURRENT.Value = IndexOf(nodeId);
        try
        {
            return await m_node.Process(jobId, activity, pool, returnVariables);
        }
        finally
        {
            CURRENT.Value = previous;
        }
    }

    /// <summary>What comes back of a node's share: without the answers the scenario lost, with a second answer of its first chunk where it answers twice.</summary>
    private async Task<IReadOnlyList<IWitVariable>> ReturnedAsync(Guid nodeId, IReadOnlyList<IWitVariable> variables)
    {
        var scenario = VisionRigScenario.Current;
        var kept = variables.Where(variable => variable.Value is not RenderAnnotatedBatchData result || !scenario.IsLost(result)).ToList();

        var answers = kept.Where(variable => variable.Value is RenderAnnotatedBatchData { Fault.Length: 0 }).ToList();
        if (answers.Count >= 2 && scenario.AnswersTwice(IndexOf(nodeId)))
        {
            var first = (RenderAnnotatedBatchData)answers[0].Value!;
            var second = first.Clone();
            second.ImagesBlobId = await m_blobs.UploadFileAsync(await m_blobs.GetLocalPathAsync(first.ImagesBlobId));
            second.AnnotationsBlobId = await m_blobs.UploadFileAsync(await m_blobs.GetLocalPathAsync(first.AnnotationsBlobId));
            answers[1].SetValue(second);
            scenario.Answers.Enqueue(new VisionRigAnswer(IndexOf(nodeId), second.FirstFrame, VisionRigBehaviours.TWICE, second));
        }

        return kept;
    }

    private int IndexOf(Guid nodeId)
    {
        for (var index = 0; index < CompatibleNodes.Count; index++)
        {
            if (CompatibleNodes[index].NodeId == nodeId)
                return index;
        }

        throw new InvalidOperationException("The host asked a node the rig does not have.");
    }

    #endregion

    #region Properties

    /// <summary>The machine the stand-in of Render's activity runs as now: its index in the rig; null outside a node.</summary>
    public static int? Current => CURRENT.Value;

    /// <summary>The nodes.</summary>
    public IReadOnlyList<IWitEngineActivityNode> CompatibleNodes { get; }

    #endregion
}
