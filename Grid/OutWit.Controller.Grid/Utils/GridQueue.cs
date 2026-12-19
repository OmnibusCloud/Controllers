using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OutWit.Controller.Grid.Model;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Grid.Utils;

/// <summary>
/// One call under the Queued strategy. Every node takes one task after another from a common queue
/// until the queue is empty. A task whose node fails goes back to the queue, and the node gets no
/// more of the call: the rule of the Balanced strategy (<see cref="GridReassignment"/>), one task at
/// a time. So a node that finds the queue empty stays as long as another one works, because that
/// one's task may still come back. The call fails when a task is left and no node is.
/// </summary>
internal sealed class GridQueue
{
    #region Constants

    private const string WARNING_NODE_FAILED = "Node {0} failed a task; the task goes back to the queue for another node, and this one gets no more of the call. {1}";

    #endregion

    #region Fields

    private readonly IWitNodesManager m_nodesManager;

    private readonly IReadOnlyList<WitGridTask> m_tasks;

    private readonly Guid m_jobId;

    private readonly GridValueRule? m_values;

    private readonly Action<string>? m_logWarning;

    private readonly Lock m_lock = new();

    private readonly Queue<int> m_waiting;

    private readonly IReadOnlyList<IWitVariable>?[] m_answers;

    private readonly WitProcessingStatus m_status;

    private TaskCompletionSource m_changed = NewSignal();

    private int m_running;

    private IWitProcessingStatus? m_lastFailure;

    #endregion

    #region Constructors

    /// <summary>
    /// A call that has not started yet.
    /// </summary>
    /// <param name="nodesManager">The nodes manager.</param>
    /// <param name="tasks">The tasks of the call.</param>
    /// <param name="jobId">The job.</param>
    /// <param name="values">What the return collection takes; null when it takes every value.</param>
    /// <param name="logWarning">Where warnings go; null when nobody listens. It is called from the nodes' own loops.</param>
    public GridQueue(IWitNodesManager nodesManager, IReadOnlyList<WitGridTask> tasks, Guid jobId, GridValueRule? values, Action<string>? logWarning)
    {
        m_nodesManager = nodesManager;
        m_tasks = tasks;
        m_jobId = jobId;
        m_values = values;
        m_logWarning = logWarning;

        m_waiting = new Queue<int>(Enumerable.Range(0, tasks.Count));
        m_answers = new IReadOnlyList<IWitVariable>?[tasks.Count];
        m_status = new WitProcessingStatus(Guid.Empty, jobId);
    }

    #endregion

    #region Functions

    /// <summary>
    /// Runs the call.
    /// </summary>
    /// <param name="nodes">The nodes that take from the queue.</param>
    /// <param name="cancellationToken">Cancels the call: no task is sent after it, and what is on its way is not waited for.</param>
    /// <returns>The status of the whole run and the values that were kept, in the order of the tasks.</returns>
    /// <exception cref="OperationCanceledException">The call was cancelled.</exception>
    public async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> RunAsync(IReadOnlyList<IWitEngineActivityNode> nodes, CancellationToken cancellationToken)
    {
        await Task.WhenAll(nodes.Select(node => WorkAsync(node, cancellationToken)).ToList());

        List<IWitVariable> variables = m_answers.Where(answer => answer != null).SelectMany(answer => answer!).ToList();

        if (m_waiting.Count == 0)
            return (m_status.Completed(TimeSpan.Zero), variables);

        if (m_lastFailure != null)
            m_status.AddChild(m_lastFailure);

        return (m_status.Failed(TimeSpan.Zero, m_lastFailure?.Message ?? GridReassignment.ERROR_ALL_FAILED), variables);
    }

    private async Task WorkAsync(IWitEngineActivityNode node, CancellationToken cancellationToken)
    {
        while (await TakeAsync(cancellationToken) is int index)
        {
            bool done = false;

            try
            {
                done = await ProcessAsync(node, index, cancellationToken);
            }
            finally
            {
                Leave(index, done);
            }

            if (!done)
                return;
        }
    }

    private async Task<bool> ProcessAsync(IWitEngineActivityNode node, int index, CancellationToken cancellationToken)
    {
        WitGridTask task = m_tasks[index];

        GridReassignment.GroupProcessResult result = await ProcessingUtils.AttemptAsync(
            () => m_nodesManager.Process(node.NodeId, m_jobId, task.Activity, task.Variables, task.AskedNames()),
            exception => m_logWarning?.Invoke(string.Format(WARNING_NODE_FAILED, node.NodeId, $"{exception.GetType().Name}: {exception.Message}")),
            cancellationToken);

        if (!result.Succeeded)
        {
            if (result.Status == null)
                return false;

            lock (m_lock)
                m_lastFailure = result.Status;

            m_logWarning?.Invoke(string.Format(WARNING_NODE_FAILED, node.NodeId, result.Status.Message));
            return false;
        }

        IReadOnlyList<IWitVariable> answers = GridAnswers.Keep(new[] { task }, result.Variables, m_values, out int unasked, out var refused);

        GridAnswers.Warn(m_logWarning, GridAnswers.Who(node.NodeId, result.Status, "task"), 1, unasked, refused, m_values);

        m_answers[index] = answers;

        if (result.Status != null)
            m_status.AddChild(result.Status);

        return true;
    }

    /// <summary>
    /// The next task for a node that has nothing to do; null when the call is over for it. With an
    /// empty queue the node waits while others work.
    /// </summary>
    private async Task<int?> TakeAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Task changed;

            lock (m_lock)
            {
                if (m_waiting.TryDequeue(out int index))
                {
                    m_running++;
                    return index;
                }

                if (m_running == 0)
                    return null;

                changed = m_changed.Task;
            }

            await changed.WaitAsync(cancellationToken);
        }
    }

    /// <summary>
    /// A node is done with a task, or gives it back. The nodes that wait hear of it when there is a
    /// task for one of them, or when nobody works any more.
    /// </summary>
    private void Leave(int index, bool done)
    {
        TaskCompletionSource? signal = null;

        lock (m_lock)
        {
            m_running--;

            if (!done)
                m_waiting.Enqueue(index);

            if (!done || m_running == 0)
            {
                signal = m_changed;
                m_changed = NewSignal();
            }
        }

        signal?.TrySetResult();
    }

    private static TaskCompletionSource NewSignal()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    #endregion
}
