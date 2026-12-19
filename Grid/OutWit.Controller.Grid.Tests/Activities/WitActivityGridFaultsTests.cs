using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OutWit.Controller.Grid.Tests.Mock;
using OutWit.Controller.Testing;
using OutWit.Engine.Interfaces;
using OutWit.Engine.Sdk;
using static OutWit.Controller.Grid.Tests.Mock.GridTestTasks;

namespace OutWit.Controller.Grid.Tests.Activities
{
    /// <summary>
    /// A script whose nodes fail, run by a real engine. A node that answers anything but
    /// "completed", one that says it ran out of time and one whose line is lost are the same to a
    /// call: its work goes to another node, for <c>Grid.ForEach</c> under both strategies and for
    /// <c>Grid.Delegate</c>. Only a cancel of the job cancels it.
    /// </summary>
    [TestFixture]
    [NonParallelizable]
    public class WitActivityGridFaultsTests
    {
        #region Constants

        private const string BALANCED = "Balanced";

        private const string QUEUED = "Queued";

        private static readonly NodeFault[] FAULTS = { NodeFault.Fails, NodeFault.AnswersCancelled, NodeFault.Throws, NodeFault.TimesOut };

        private static readonly string[] STRATEGIES = { BALANCED, QUEUED };

        #endregion

        #region Fields

        private string m_controllersPath = null!;

        private TestLog m_log = null!;

        private MockFaultyNodesManager m_nodes = null!;

        #endregion

        #region Initialization

        [OneTimeSetUp]
        public void OneTimeSetup()
        {
            m_controllersPath = TestControllers.FindPath() ?? throw new DirectoryNotFoundException("@Controllers directory not found");
        }

        [SetUp]
        public void Setup()
        {
            m_log = new TestLog();
            m_nodes = new MockFaultyNodesManager { CompatibleNodes = new[] { Node(30), Node(20), Node(10) } };

            WitEngineSdk.Instance.Reload(Guid.NewGuid(), m_nodes, false, m_log, m_controllersPath);
        }

        #endregion

        #region Tools

        private static JobRun ForEach(string strategy, int items)
        {
            return JobRun.OfBody($"""
                                  ProcessingOptions:opts = ProcessingOptions("{strategy}");
                                  IntCollection:out = [7, 7];
                                  out = Grid.ForEach(item in [{string.Join(", ", Enumerable.Range(1, items))}], opts) => Int(item);
                                  Trace("the call is over");
                                  """);
        }

        private static JobRun Delegate()
        {
            return JobRun.OfBody("""
                                 Int:out = Int(5);
                                 Int:value = Int(10);
                                 out = Grid.Delegate() => Int(value);
                                 Trace("the call is over");
                                 """);
        }

        private static IEnumerable<int> Numbers(object? value)
        {
            return ((IEnumerable<int>)value!).OrderBy(number => number);
        }

        private void Fault(NodeFault fault, params IWitEngineActivityNode[] nodes)
        {
            m_nodes.Fault = nodeId => nodes.Any(node => node.NodeId == nodeId) ? fault : NodeFault.None;
        }

        #endregion

        #region ForEach Tests

        [Test]
        public void TheItemsOfANodeThatFailsAreDoneByTheOthersTest(
            [ValueSource(nameof(STRATEGIES))] string strategy, [ValueSource(nameof(FAULTS))] NodeFault fault)
        {
            Fault(fault, m_nodes.CompatibleNodes[0]);

            var run = ForEach(strategy, 6).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
            Assert.That(Numbers(run["out"]), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
            Assert.That(run.Messages, Does.Contain("the call is over"));
            Assert.That(m_nodes.CallsTo(m_nodes.CompatibleNodes[0]), Is.EqualTo(1));
            Assert.That(m_log.Warnings, Is.Not.Empty, "a lost node is said");
        }

        [Test]
        public void ACallWhoseNodesAllFailFailsTheJobTest(
            [ValueSource(nameof(STRATEGIES))] string strategy, [ValueSource(nameof(FAULTS))] NodeFault fault)
        {
            // A timeout passed for a cancel: the activity ended as cancelled, the script went on with
            // the old values and the job completed.
            Fault(fault, m_nodes.CompatibleNodes.ToArray());

            var run = ForEach(strategy, 6).Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(run.Messages, Does.Not.Contain("the call is over"));
        }

        [TestCaseSource(nameof(STRATEGIES))]
        public void ACancelledCallSendsNothingMoreTest(string strategy)
        {
            // Under Queued the nodes went on until the queue was empty.
            const int ITEMS = 300;

            var run = ForEach(strategy, ITEMS);

            m_nodes.Before = call =>
            {
                if (call == 1)
                    run.Cancel();

                return Task.Delay(1);
            };

            run.Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Cancelled));
            Assert.That(run.Messages, Does.Not.Contain("the call is over"));

            Thread.Sleep(JobWaits.MOMENT);

            Assert.That(m_nodes.Calls.Count, Is.LessThan(50), "what was on its way may still come, and nothing new is sent");
        }

        #endregion

        #region Delegate Tests

        [TestCaseSource(nameof(FAULTS))]
        public void ADelegatedActivityGoesToTheNextNodeWhenTheFastestFailsTest(NodeFault fault)
        {
            Fault(fault, m_nodes.CompatibleNodes[0]);

            var run = Delegate().Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
            Assert.That(run["out"], Is.EqualTo(10));
            Assert.That(m_nodes.Calls.Select(call => call.NodeId), Is.EqualTo(m_nodes.CompatibleNodes.Take(2).Select(node => node.NodeId)), "the fastest first, then the next one");
        }

        [TestCaseSource(nameof(FAULTS))]
        public void ADelegatedActivityThatFailsOnEveryNodeFailsTheJobTest(NodeFault fault)
        {
            Fault(fault, m_nodes.CompatibleNodes.ToArray());

            var run = Delegate().Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Failed));
            Assert.That(run.Messages, Does.Not.Contain("the call is over"));
            Assert.That(run["out"], Is.EqualTo(5));
            Assert.That(m_nodes.Calls, Has.Count.EqualTo(3));

            if (fault == NodeFault.Fails)
                Assert.That(run.Status.Message, Does.Contain(MockFaultyNodesManager.FAILURE), "the node's own message");
        }

        [Test]
        public void ADelegatedActivityThatCompletesRunsOnceAsBeforeTest()
        {
            var run = Delegate().Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Completed), run.Status.Message);
            Assert.That(m_nodes.Calls, Is.EqualTo(new[] { (m_nodes.CompatibleNodes[0].NodeId, 1) }));
            Assert.That(m_log.Warnings, Is.Empty);
        }

        [Test]
        public void ACancelledDelegationSendsNothingMoreTest()
        {
            var run = Delegate();

            m_nodes.Fault = _ => NodeFault.Fails;
            m_nodes.Before = _ =>
            {
                run.Cancel();

                return Task.CompletedTask;
            };

            run.Start().Finish();

            Assert.That(run.Result, Is.EqualTo(WitProcessingResult.Cancelled));
            Assert.That(m_nodes.Calls, Has.Count.EqualTo(1));
        }

        #endregion
    }
}
