using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OutWit.Engine.Data.Status;
using OutWit.Engine.Interfaces;

namespace OutWit.Controller.Grid.Tests.Mock
{
    /// <summary>
    /// A nodes manager over the in-process node whose nodes fail as a test says. Every call is
    /// written down before it is decided what becomes of it. A node that does the work answers on a
    /// thread of its own, as real nodes do.
    /// </summary>
    internal sealed class MockFaultyNodesManager : IWitNodesManager
    {
        #region Constants

        public const string FAILURE = "the node could not do it";

        #endregion

        #region Fields

        private readonly MockNodesManager m_nodes = new();

        private int m_calls;

        #endregion

        #region Functions

        private async Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> Answer(Guid nodeId, Guid jobId, int tasks,
            Func<Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)>> work)
        {
            lock (Calls)
                Calls.Add((nodeId, tasks));

            int call = Interlocked.Increment(ref m_calls);

            await Task.Yield();

            if (Before != null)
                await Before(call);

            return Fault(nodeId) switch
            {
                NodeFault.Fails => (new WitProcessingStatus(nodeId, jobId).Failed(TimeSpan.Zero, FAILURE), Array.Empty<IWitVariable>()),
                NodeFault.AnswersCancelled => (new WitProcessingStatus(nodeId, jobId).Cancelled(TimeSpan.Zero), Array.Empty<IWitVariable>()),
                NodeFault.Throws => throw new TimeoutException("the line is lost"),
                NodeFault.TimesOut => throw new TaskCanceledException("the request ran out of time"),
                _ => await work()
            };
        }

        #endregion

        #region IWitNodesManager

        public Task<IReadOnlyList<IWitEngineActivityNode>> GetCompatibleNodes<TActivity>(IWitProcessingOptions options)
            where TActivity : IWitActivity
        {
            return Task.FromResult(CompatibleNodes);
        }

        public Task<IReadOnlyList<IWitEngineActivityNode>> GetCompatibleNodes(Type activityType, IWitProcessingOptions options)
        {
            return Task.FromResult(CompatibleNodes);
        }

        public Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> Process(Guid nodeId, Guid jobId, IWitActivity activity,
            IWitVariablesCollection pool, IReadOnlyList<string> returnVariables)
        {
            return Answer(nodeId, jobId, 1, () =>
            {
                if (!WithoutEngine)
                    return m_nodes.Process(nodeId, jobId, activity, pool, returnVariables);

                var request = new WitNodeTaskRequest { Activity = activity, Pool = pool, ReturnVariables = returnVariables };

                return Task.FromResult<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)>(
                    (new WitProcessingStatus(nodeId, jobId).Completed(TimeSpan.Zero), MockAnsweringNodesManager.Honest(nodeId, request)));
            });
        }

        public Task<(IWitProcessingStatus, IReadOnlyList<IWitVariable>)> ProcessBatch(Guid nodeId, Guid jobId,
            IReadOnlyList<WitNodeTaskRequest> requests, bool canRunInParallelOnClient)
        {
            return Answer(nodeId, jobId, requests.Count, () => m_nodes.ProcessBatch(nodeId, jobId, requests, canRunInParallelOnClient));
        }

        #endregion

        #region Properties

        /// <summary>The nodes a call may use.</summary>
        public IReadOnlyList<IWitEngineActivityNode> CompatibleNodes { get; set; } = Array.Empty<IWitEngineActivityNode>();

        /// <summary>
        /// True when a task that travels alone is not run and gets a made-up honest answer: for tasks
        /// built without a script, whose activity no node could run.
        /// </summary>
        public bool WithoutEngine { get; set; }

        /// <summary>What becomes of a call to a node.</summary>
        public Func<Guid, NodeFault> Fault { get; set; } = _ => NodeFault.None;

        /// <summary>What a call waits for before it is answered, given its number from 1; null when for nothing.</summary>
        public Func<int, Task>? Before { get; set; }

        /// <summary>Every call, in the order they came: the node and how many tasks it was sent.</summary>
        public List<(Guid NodeId, int Tasks)> Calls { get; } = new();

        /// <summary>How many times a node was called.</summary>
        /// <param name="node">The node.</param>
        /// <returns>The number of calls.</returns>
        public int CallsTo(IWitEngineActivityNode node)
        {
            lock (Calls)
                return Calls.Count(call => call.NodeId == node.NodeId);
        }

        #endregion
    }
}
