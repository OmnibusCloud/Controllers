using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Vision.Live.KitTests.Mock;

/// <summary>
/// The kit's in-process nodes over one node engine that runs the real Render: real task building and serialization, no
/// network. Each node has an id of its own, so the copies of a chunk (<c>Grid.Replicas</c>) go to different ones. They
/// render one task at a time between them: a build server has a few cores, and Blender takes them all.
/// </summary>
internal sealed class VisionKitNodes : IWitNodesManager
{
    #region Fields

    private readonly IWitEngineNode m_node;

    private readonly SemaphoreSlim m_one = new(1, 1);

    #endregion

    #region Constructors

    /// <summary>
    /// Makes the nodes.
    /// </summary>
    /// <param name="node">The in-process node engine every one of them runs on.</param>
    /// <param name="nodes">How many.</param>
    public VisionKitNodes(IWitEngineNode node, int nodes)
    {
        m_node = node;
        CompatibleNodes = [.. Enumerable.Range(0, nodes).Select(_ => (IWitEngineActivityNode)new VisionKitNode())];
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
        await m_one.WaitAsync();
        try
        {
            return await m_node.Process(jobId, activity, pool, returnVariables);
        }
        finally
        {
            m_one.Release();
        }
    }

    /// <inheritdoc />
    public async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> ProcessBatch(Guid nodeId, Guid jobId, IReadOnlyList<WitNodeTaskRequest> requests,
        bool canRunInParallelOnClient)
    {
        var all = new List<IWitVariable>();
        IWitProcessingStatus? last = null;
        foreach (var request in requests)
        {
            var (status, variables) = await Process(nodeId, jobId, request.Activity, request.Pool, request.ReturnVariables);
            last = status;
            all.AddRange(variables);
            if (status.Result == WitProcessingResult.Failed)
                return (status, all);
        }

        return (last ?? throw new InvalidOperationException("No requests provided"), all);
    }

    #endregion

    #region Properties

    /// <summary>The nodes.</summary>
    public IReadOnlyList<IWitEngineActivityNode> CompatibleNodes { get; }

    #endregion
}
