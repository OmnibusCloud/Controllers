using OutWit.Engine.Interfaces;
using OutWit.Math.Simulation.Model.Parareal;

namespace OutWit.Controller.Simulation.Parareal.Tests.Mock;

/// <summary>
/// Honest in-process nodes whose answers a test may change on their way back: what a faulty machine
/// looks like from the server.
/// </summary>
internal sealed class FaultyAnswersNodesManager : IWitNodesManager
{
    #region Fields

    private readonly SimulationTestNodesManager m_nodes;

    #endregion

    #region Constructors

    public FaultyAnswersNodesManager(IWitEngineNode node)
    {
        m_nodes = new SimulationTestNodesManager(node);
    }

    #endregion

    #region IWitNodesManager

    public Task<IReadOnlyList<IWitEngineActivityNode>> GetCompatibleNodes<TActivity>(IWitProcessingOptions options)
        where TActivity : IWitActivity
    {
        return m_nodes.GetCompatibleNodes<TActivity>(options);
    }

    public Task<IReadOnlyList<IWitEngineActivityNode>> GetCompatibleNodes(Type activityType, IWitProcessingOptions options)
    {
        return m_nodes.GetCompatibleNodes(activityType, options);
    }

    public Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> Process(
        Guid nodeId,
        Guid jobId,
        IWitActivity activity,
        IWitVariablesCollection pool,
        IReadOnlyList<string> returnVariables)
    {
        return m_nodes.Process(nodeId, jobId, activity, pool, returnVariables);
    }

    public async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> ProcessBatch(
        Guid nodeId,
        Guid jobId,
        IReadOnlyList<WitNodeTaskRequest> requests,
        bool canRunInParallelOnClient)
    {
        var (status, variables) = await m_nodes.ProcessBatch(nodeId, jobId, requests, canRunInParallelOnClient);

        foreach (var answer in variables.Select(variable => variable.Value).OfType<PararealResultData>())
            Change?.Invoke(answer);

        return (status, variables);
    }

    #endregion

    #region Properties

    /// <summary>Changes an answer in place; null for none.</summary>
    public Action<PararealResultData>? Change { get; set; }

    #endregion
}
