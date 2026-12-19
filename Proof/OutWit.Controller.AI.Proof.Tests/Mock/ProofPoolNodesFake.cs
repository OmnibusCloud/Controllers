using OutWit.Engine.Data.Benchmark;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.AI.Proof.Tests.Mock;

/// <summary>
/// A host's nodes manager that answers one question: which machines take an activity. Each activity has its
/// own machines, with the measurements a host knows of them; it gives no work, and may be unable to answer.
/// </summary>
internal sealed class ProofPoolNodesFake : IWitNodesManager
{
    #region Fields

    private readonly Dictionary<Type, IReadOnlyList<IWitEngineActivityNode>> m_nodes = [];

    #endregion

    #region Functions

    /// <summary>Puts the machines of an activity, unmeasured.</summary>
    /// <typeparam name="TActivity">The activity.</typeparam>
    /// <param name="machines">How many.</param>
    /// <returns>The manager, for the next activity.</returns>
    public ProofPoolNodesFake With<TActivity>(int machines) where TActivity : IWitActivity
    {
        return With<TActivity>([.. Enumerable.Repeat(WitBenchmarkResult.Default, machines)]);
    }

    /// <summary>Puts the machines of an activity by what each measured.</summary>
    /// <typeparam name="TActivity">The activity.</typeparam>
    /// <param name="measured">A measurement for each machine.</param>
    /// <returns>The manager, for the next activity.</returns>
    public ProofPoolNodesFake With<TActivity>(params IWitBenchmarkResult[] measured) where TActivity : IWitActivity
    {
        m_nodes[typeof(TActivity)] = [.. measured.Select(result => new ProofTestActivityNode(result))];
        return this;
    }

    #endregion

    #region IWitNodesManager

    /// <inheritdoc />
    public Task<IReadOnlyList<IWitEngineActivityNode>> GetCompatibleNodes<TActivity>(IWitProcessingOptions options) where TActivity : IWitActivity
    {
        return GetCompatibleNodes(typeof(TActivity), options);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<IWitEngineActivityNode>> GetCompatibleNodes(Type activityType, IWitProcessingOptions options)
    {
        return Failure == null ? Task.FromResult(m_nodes.GetValueOrDefault(activityType) ?? []) : Task.FromException<IReadOnlyList<IWitEngineActivityNode>>(Failure);
    }

    /// <inheritdoc />
    public Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> Process(Guid nodeId, Guid jobId, IWitActivity activity, IWitVariablesCollection pool, IReadOnlyList<string> returnVariables)
    {
        throw new NotSupportedException("these machines are counted and given no work");
    }

    /// <inheritdoc />
    public Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> ProcessBatch(Guid nodeId, Guid jobId, IReadOnlyList<WitNodeTaskRequest> requests, bool canRunInParallelOnClient)
    {
        throw new NotSupportedException("these machines are counted and given no work");
    }

    #endregion

    #region Properties

    /// <summary>What asking for machines ends with; null: an answer.</summary>
    public Exception? Failure { get; init; }

    /// <summary>Every machine's id.</summary>
    public IEnumerable<Guid> Ids => m_nodes.Values.SelectMany(nodes => nodes).Select(node => node.NodeId);

    #endregion
}
