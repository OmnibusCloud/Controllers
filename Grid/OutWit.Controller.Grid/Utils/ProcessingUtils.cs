using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OutWit.Controller.Grid.Model;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Grid.Utils;

public static class ProcessingUtils
{
    /// <summary>
    /// Runs the tasks under the Queued strategy for a call whose return collection takes every value:
    /// the nodes take one task after another from a common queue.
    /// </summary>
    /// <param name="nodesManager">The nodes manager.</param>
    /// <param name="nodes">The nodes that take from the queue.</param>
    /// <param name="tasks">The tasks of the call.</param>
    /// <param name="jobId">The job.</param>
    /// <returns>The status of the whole run and the values that were kept, in the order of the tasks.</returns>
    /// <exception cref="InvalidOperationException">There is no node to run the tasks.</exception>
    public static Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> ProcessQueued(
        this IWitNodesManager nodesManager,
        IReadOnlyList<IWitEngineActivityNode> nodes,
        IReadOnlyList<WitGridTask> tasks,
        Guid jobId)
    {
        return nodesManager.ProcessQueued(nodes, tasks, jobId, null, null);
    }

    /// <summary>
    /// Runs the tasks under the Queued strategy: the nodes take one task after another from a common
    /// queue. Every answer is held as a batch's answer is under the Balanced strategy: of what a node
    /// returns for a task, the value under the name that task asked for is kept, once, when the return
    /// collection would take it; anything else is left out with a warning, and the task then has no
    /// answer. A task without an answer is not sent again. A return collection that asks to be told
    /// which item each value answers is told of a value as it is kept: in the loop of the node that
    /// answered, so from several threads at once when several nodes answer.
    ///
    /// A node that fails is also held as under the Balanced strategy: its task goes to another node,
    /// it gets no more of the call, and the run fails only when a task is left and no node is.
    /// </summary>
    /// <param name="nodesManager">The nodes manager.</param>
    /// <param name="nodes">The nodes that take from the queue.</param>
    /// <param name="tasks">The tasks of the call.</param>
    /// <param name="jobId">The job.</param>
    /// <param name="values">What the return collection takes; null when it takes every value. The rule of a collection that asks to be told tells it from the nodes' own loops.</param>
    /// <param name="logWarning">Where warnings go; null when nobody listens. It is called from the nodes' own loops.</param>
    /// <returns>The status of the whole run and the values that were kept, in the order of the tasks.</returns>
    /// <exception cref="InvalidOperationException">There is no node to run the tasks.</exception>
    public static Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> ProcessQueued(
        this IWitNodesManager nodesManager,
        IReadOnlyList<IWitEngineActivityNode> nodes,
        IReadOnlyList<WitGridTask> tasks,
        Guid jobId,
        GridValueRule? values,
        Action<string>? logWarning)
    {
        return nodesManager.ProcessQueued(nodes, tasks, jobId, values, logWarning, CancellationToken.None);
    }

    /// <summary>
    /// Runs the tasks under the Queued strategy, like the overload without a token, until the job is
    /// cancelled: no task is sent after that, and what is on its way is not waited for.
    /// </summary>
    /// <param name="nodesManager">The nodes manager.</param>
    /// <param name="nodes">The nodes that take from the queue.</param>
    /// <param name="tasks">The tasks of the call.</param>
    /// <param name="jobId">The job.</param>
    /// <param name="values">What the return collection takes; null when it takes every value.</param>
    /// <param name="logWarning">Where warnings go; null when nobody listens. It is called from the nodes' own loops.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The status of the whole run and the values that were kept, in the order of the tasks.</returns>
    /// <exception cref="InvalidOperationException">There is no node to run the tasks.</exception>
    /// <exception cref="OperationCanceledException">The call was cancelled.</exception>
    public static async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> ProcessQueued(
        this IWitNodesManager nodesManager,
        IReadOnlyList<IWitEngineActivityNode> nodes,
        IReadOnlyList<WitGridTask> tasks,
        Guid jobId,
        GridValueRule? values,
        Action<string>? logWarning,
        CancellationToken cancellationToken)
    {
        if (nodes.Count == 0)
            throw new InvalidOperationException("No compatible nodes available for queued processing.");

        return await new GridQueue(nodesManager, tasks, jobId, values, logWarning).RunAsync(nodes, cancellationToken);
    }

    /// <summary>
    /// Runs a node's batch on that node or, when it cannot take it, on a node the server chooses.
    /// </summary>
    /// <param name="me">The nodes manager.</param>
    /// <param name="group">The node and its tasks.</param>
    /// <param name="jobId">The job.</param>
    /// <param name="inParallel">Whether the node may run the batch's tasks at once.</param>
    /// <returns>The batch status and its return variables.</returns>
    public static Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> Process(this IWitNodesManager me, WitGridTaskGroup group, Guid jobId, bool inParallel)
    {
        return me.Process(group, jobId, inParallel, exactNode: false);
    }

    /// <summary>
    /// Runs a node's batch. Each task asks the node for one value: the one under its own return slot.
    /// </summary>
    /// <param name="me">The nodes manager.</param>
    /// <param name="group">The node and its tasks.</param>
    /// <param name="jobId">The job.</param>
    /// <param name="inParallel">Whether the node may run the batch's tasks at once.</param>
    /// <param name="exactNode">True when the batch must run on exactly this node or come back failed.</param>
    /// <returns>The batch status and its return variables.</returns>
    public static async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> Process(this IWitNodesManager me, WitGridTaskGroup group, Guid jobId, bool inParallel, bool exactNode)
    {
        _ = inParallel;

        var requests = group.Select(task => new WitNodeTaskRequest
        {
            Activity = task.Activity,
            Pool = task.Variables,
            ReturnVariables = task.AskedNames(),
            ExactNode = exactNode
        }).ToList();

        return await me.ProcessBatch(
            group.Node.NodeId,
            jobId,
            requests,
            inParallel);
    }

    /// <summary>
    /// Asks a node and says whether it did the work. It did when its status says "completed": one
    /// that says anything else, and a call that throws, are a node that failed, and the work can go to
    /// another one. The exception of a request that ran out of time is the exception of a cancel as
    /// well, so only the job's own token says which it is.
    /// </summary>
    /// <param name="ask">Asks the node.</param>
    /// <param name="threw">Told of the exception when the call threw. It may name a machine, so it belongs in the log and not in a job's status.</param>
    /// <param name="cancellationToken">The job's token. After a cancel the node is not waited for.</param>
    /// <returns>Whether the node did the work, its status (null when the call threw) and what it returned.</returns>
    /// <exception cref="OperationCanceledException">The job was cancelled.</exception>
    internal static async Task<GridReassignment.GroupProcessResult> AttemptAsync(
        Func<Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)>> ask,
        Action<Exception> threw,
        CancellationToken cancellationToken)
    {
        Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)>? asking = null;

        try
        {
            asking = ask();

            var (status, variables) = await asking.WaitAsync(cancellationToken);

            if (status.Result == WitProcessingResult.Completed)
                return new GridReassignment.GroupProcessResult(true, status, variables);

            cancellationToken.ThrowIfCancellationRequested();

            return new GridReassignment.GroupProcessResult(false, status, variables);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            // The node goes on until it is done; what becomes of it is nobody's business any more.
            _ = asking?.ContinueWith(late => { _ = late.Exception; }, TaskScheduler.Default);

            throw new OperationCanceledException(cancellationToken);
        }
        catch (Exception exception)
        {
            threw(exception);

            return new GridReassignment.GroupProcessResult(false, null, Array.Empty<IWitVariable>());
        }
    }
}
