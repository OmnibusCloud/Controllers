using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OutWit.Controller.Grid.Model;
using OutWit.Controller.Grid.Tests.Mock;
using OutWit.Controller.Grid.Utils;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using static OutWit.Controller.Grid.Tests.Mock.GridTestTasks;

namespace OutWit.Controller.Grid.Tests.Utils
{
    /// <summary>
    /// The Queued strategy when a node fails: the task goes back to the queue, the node gets no more
    /// of the call, and the call fails only when no node is left. Up to 1.4.0 the first node that
    /// failed ended the call, and a call that threw lost every value.
    /// </summary>
    [TestFixture]
    public class ProcessingUtilsQueuedFaultsTests
    {
        #region Constants

        private const int TASKS = 40;

        private static readonly NodeFault[] FAULTS = { NodeFault.Fails, NodeFault.AnswersCancelled, NodeFault.Throws, NodeFault.TimesOut };

        #endregion

        #region Tools

        private static IReadOnlyList<WitGridTask> MakeTasks(int count)
        {
            return Enumerable.Range(0, count).Select(index => Built(index)).ToList();
        }

        private static async Task<(IWitProcessingStatus Status, IReadOnlyList<string> Slots, IReadOnlyList<string> Warnings)> RunAsync(
            MockFaultyNodesManager manager, int tasks = TASKS)
        {
            var warnings = new List<string>();

            var (status, variables) = await manager
                .ProcessQueued(manager.CompatibleNodes, MakeTasks(tasks), Guid.NewGuid(), null, warning =>
                {
                    lock (warnings)
                        warnings.Add(warning);
                })
                .WaitAsync(JobWaits.LIMIT);

            return (status, variables.Select(variable => variable.Name).ToList(), warnings);
        }

        private static IReadOnlyList<string> Slots(int count)
        {
            return Enumerable.Range(0, count).Select(ReturnName).ToList();
        }

        #endregion

        #region Lost Node Tests

        [TestCaseSource(nameof(FAULTS))]
        public async Task ATaskOfANodeThatFailedGoesToAnotherNodeTest(NodeFault fault)
        {
            var bad = Node(30);
            var manager = new MockFaultyNodesManager
            {
                WithoutEngine = true,
                CompatibleNodes = new[] { bad, Node(20), Node(10) },
                Fault = nodeId => nodeId == bad.NodeId ? fault : NodeFault.None
            };

            var (status, slots, warnings) = await RunAsync(manager);

            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
            Assert.That(slots, Is.EqualTo(Slots(TASKS)), "every task has its value, in the order of the tasks");
            Assert.That(manager.CallsTo(bad), Is.EqualTo(1), "a node that failed gets nothing more of the call");
            Assert.That(manager.Calls, Has.Count.EqualTo(TASKS + 1));
            Assert.That(warnings, Has.Count.EqualTo(1));
            Assert.That(warnings[0], Does.Contain(bad.NodeId.ToString()).And.Contain("another node"));
        }

        [TestCaseSource(nameof(FAULTS))]
        public async Task TheLastTaskOfAFailedNodeIsTakenByANodeThatHadNothingLeftToDoTest(NodeFault fault)
        {
            // Two tasks, two nodes. The healthy node is done and finds the queue empty before the other
            // one fails: it has to be there still.
            var bad = Node(20);
            var healthy = Node(10);
            var healthyIsDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var manager = new MockFaultyNodesManager
            {
                WithoutEngine = true,
                CompatibleNodes = new[] { bad, healthy },
                Fault = nodeId => nodeId == bad.NodeId ? fault : NodeFault.None
            };
            manager.Before = async call =>
            {
                if (call == 1)
                {
                    await healthyIsDone.Task;
                    await Task.Delay(JobWaits.MOMENT);
                }
                else
                    healthyIsDone.TrySetResult();
            };

            var (status, slots, _) = await RunAsync(manager, tasks: 2);

            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Completed), status.Message);
            Assert.That(slots, Is.EqualTo(Slots(2)));
            Assert.That(manager.CallsTo(healthy), Is.EqualTo(2));
        }

        [Test]
        public async Task ARunWithoutANodeLeftFailsWithTheLastNodesMessageTest()
        {
            var nodes = new[] { Node(30), Node(20), Node(10) };
            var manager = new MockFaultyNodesManager { WithoutEngine = true, CompatibleNodes = nodes, Fault = _ => NodeFault.Fails };

            var (status, slots, _) = await RunAsync(manager);

            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(status.Message, Is.EqualTo(MockFaultyNodesManager.FAILURE));
            Assert.That(slots, Is.Empty);
            Assert.That(nodes.Select(manager.CallsTo), Is.All.EqualTo(1), "every node had its chance, once");
        }

        [TestCase(NodeFault.Throws)]
        [TestCase(NodeFault.TimesOut)]
        public async Task ARunWhoseNodesAllThrowFailsAndDoesNotThrowTest(NodeFault fault)
        {
            // What an exception says may name a machine. It goes to the log; the status says what happened.
            var manager = new MockFaultyNodesManager { WithoutEngine = true, CompatibleNodes = new[] { Node(20), Node(10) }, Fault = _ => fault };

            var (status, _, warnings) = await RunAsync(manager);

            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(status.Message, Is.Not.Empty.And.Not.Contain("line is lost").And.Not.Contain("ran out of time"));
            Assert.That(warnings, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task ATaskThatFailsEverywhereCostsNoOtherTaskItsValueTest()
        {
            // The item is at fault and not the nodes. The other tasks are done before it has taken the
            // last node out, and what they returned is there.
            var manager = new MockAnsweringNodesManager((nodeId, request) =>
                request.ReturnVariables.Contains(ReturnName(0)) ? null : MockAnsweringNodesManager.Honest(nodeId, request));

            var (status, variables) = await manager.ProcessQueued(new[] { Node(20), Node(10) }, MakeTasks(6), Guid.NewGuid(), null, null);

            Assert.That(status.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(variables.Select(variable => variable.Name), Is.EqualTo(Slots(6).Skip(1)));
        }

        #endregion
    }
}
